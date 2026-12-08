using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Ekyc;
namespace SOS.Tests.ExternalServices;
[TestClass]
public sealed class EkycAdapterTests
{
    private const string TestDocumentNumber = "000000000001";
    private static readonly byte[] TestDocumentKey = Enumerable.Repeat((byte)0x29, 32).ToArray();
    private static VnptEkycProvider Provider(HttpClient http, string? key = null) => new(http, Options.Create(new VnptEkycOptions {
        BaseUrl = "https://vnpt.invalid/", AccessToken = "Bearer unit-test-token", TokenId = "unit-id", TokenKey = "unit-key" }),
        Options.Create(new EkycOptions { DocumentHmacKey = key ?? Convert.ToBase64String(TestDocumentKey) }));
    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    private static EkycImages Images() => new(new([255,216,255,0,0,0,0,0,0,0,0,0],"front.jpg","image/jpeg"),
        new([255,216,255,0,0,0,0,0,0,0,0,0],"back.jpg","image/jpeg"),new([255,216,255,0,0,0,0,0,0,0,0,0],"selfie.jpg","image/jpeg"));
    [TestMethod]
    [TestCategory("UT360-01")]
    public async Task UT360_01_VerifyAsync_ValidImages_UsesOpaqueSessionAndFingerprint()
    {
        // Arrange: Chuẩn bị ba ảnh hợp lệ và phản hồi nhận dạng đã giả lập.
        // Act: Gọi VerifyAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh gửi đủ yêu cầu, chỉ trả dấu vân tay ẩn danh và không lộ mã giấy tờ.
        var id = Guid.NewGuid(); var paths = new List<string>(); var upload = 0;
        using var handler = new Handler(async request => {
            Assert.AreEqual("Bearer", request.Headers.Authorization!.Scheme); Assert.AreEqual("unit-test-token", request.Headers.Authorization.Parameter);
            Assert.AreEqual("unit-id", request.Headers.GetValues("Token-id").Single()); Assert.AreEqual("unit-key", request.Headers.GetValues("Token-key").Single());
            var path = request.RequestUri!.AbsolutePath; paths.Add(path);
            if (path == "/file-service/addFile") {
                var form = (MultipartFormDataContent)request.Content!; var fields = form.ToDictionary(x => x.Headers.ContentDisposition!.Name!.Trim('"'));
                Assert.AreEqual(3, fields.Count); Assert.AreEqual("image/jpeg", fields["file"].Headers.ContentType!.MediaType);
                Assert.AreEqual("ekyc", await fields["description"].ReadAsStringAsync());
                return Json($"{{\"object\":{{\"hash\":\"hash-{++upload}\"}}}}");
            }
            var text = await request.Content!.ReadAsStringAsync(); Assert.IsFalse(text.Contains("unit-test-token"));
            using var document = JsonDocument.Parse(text); var body = document.RootElement;
            Assert.AreEqual($"sos-{id:N}", body.GetProperty("token").GetString()); Assert.AreEqual(body.GetProperty("token").GetString(), body.GetProperty("client_session").GetString());
            if (path == "/ai/v1/ocr/id") {
                Assert.AreEqual(7, body.EnumerateObject().Count()); Assert.AreEqual("hash-1", body.GetProperty("img_front").GetString()); Assert.AreEqual("hash-2", body.GetProperty("img_back").GetString());
                Assert.AreEqual(0, body.GetProperty("step_id").GetInt32()); Assert.IsFalse(body.GetProperty("validate_postcode").GetBoolean()); Assert.AreEqual("0,0",body.GetProperty("crop_param").GetString());
                return Json(JsonSerializer.Serialize(new { @object = new { id = $" {TestDocumentNumber} " } }));
            }
            if (path == "/ai/v1/face/compare") {
                Assert.AreEqual(4,body.EnumerateObject().Count()); Assert.AreEqual("hash-1",body.GetProperty("img_front").GetString()); Assert.AreEqual("hash-3",body.GetProperty("img_face").GetString());
                return Json("{\"object\":{\"msg\":\"MATCH\"}}");
            }
            Assert.AreEqual(path.Contains("card") ? 4 : 3,body.EnumerateObject().Count());
            Assert.AreEqual(path.Contains("face") ? "hash-3" : paths.Count == 4 ? "hash-1" : "hash-2", body.GetProperty("img").GetString());
            return Json("{\"object\":{\"liveness\":\"success\"}}");
        });
        using var client = new HttpClient(handler); using var images = Images();
        var result = await Provider(client).VerifyAsync(id,images,default);
        Assert.AreEqual(3,upload); Assert.AreEqual(8,paths.Count); Assert.IsTrue(EkycVerdicts.AllPassed(result.Steps));
        var expected = HMACSHA256.HashData(TestDocumentKey, Encoding.UTF8.GetBytes($"sos:ekyc:vn:cccd:v1:{TestDocumentNumber}"));
        CollectionAssert.AreEqual(expected, result.DocumentFingerprint);
        var serialized = JsonSerializer.Serialize(result);
        Assert.IsFalse(serialized.Contains(TestDocumentNumber));
        Assert.IsFalse(serialized.Contains("DocumentFingerprint"));
    }
    [TestMethod]
    [TestCategory("UT360-02")]
    public async Task UT360_02_VerifyAsync_RecognizedEnvelope_UsesValidPayload()
    {
        // Arrange: Chuẩn bị phản hồi IDG có dữ liệu xác minh hợp lệ.
        // Act: Gọi VerifyAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh giữ dữ liệu và tạo dấu vân tay.
        using var handler = new Handler(request => Task.FromResult(Json(request.RequestUri!.AbsolutePath switch {
            "/file-service/addFile" => "{\"message\":\"IDG-00000000\",\"object\":{\"hash\":\"synthetic-upload\"}}",
            "/ai/v1/ocr/id" => JsonSerializer.Serialize(new { message = "IDG-00000000", @object = new { id = TestDocumentNumber } }),
            "/ai/v1/face/compare" => "{\"message\":\"IDG-00000000\",\"object\":{\"msg\":\"MATCH\"}}",
            _ => "{\"message\":\"IDG-00000000\",\"object\":{\"liveness\":\"success\"}}"
        })));
        using var client = new HttpClient(handler); using var images = Images();
        var result = await Provider(client).VerifyAsync(Guid.NewGuid(),images,default);
        Assert.IsNull(result.ErrorCode); Assert.IsTrue(EkycVerdicts.AllPassed(result.Steps));
        Assert.IsNotNull(result.DocumentFingerprint);
    }

    [TestMethod]
    [DataRow(null, DisplayName = "UT360_03_VerifyAsync_InvalidDocumentNumber_StaysUnverified")]
    [DataRow("000000001", DisplayName = "UT360_04_VerifyAsync_InvalidDocumentNumber_StaysUnverified")]
    [DataRow("00000000000X", DisplayName = "UT360_05_VerifyAsync_InvalidDocumentNumber_StaysUnverified")]
    public async Task OcrWithoutUsableIdentificationNumberCannotVerify(string? number)
    {
        // Arrange: Chuẩn bị OCR thiếu mã giấy tờ đúng định dạng.
        // Act: Gọi VerifyAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không xác minh và không tạo dấu vân tay.
        using var handler = new Handler(request => Task.FromResult(Json(request.RequestUri!.AbsolutePath switch
        {
            "/file-service/addFile" => "{\"object\":{\"hash\":\"synthetic-upload\"}}",
            "/ai/v1/ocr/id" => JsonSerializer.Serialize(new { @object = new { id = number, name = "Synthetic" } }),
            "/ai/v1/face/compare" => "{\"object\":{\"msg\":\"MATCH\"}}",
            _ => "{\"object\":{\"liveness\":\"success\"}}"
        })));
        using var client = new HttpClient(handler);
        using var images = Images();
        var result = await Provider(client).VerifyAsync(Guid.NewGuid(), images, default);
        Assert.AreEqual("DOCUMENT_NUMBER_UNAVAILABLE", result.ErrorCode);
        Assert.IsFalse(EkycVerdicts.AllPassed(result.Steps));
        Assert.IsNull(result.DocumentFingerprint);
    }

    [TestMethod]
    [TestCategory("UT360-06")]
    public async Task UT360_06_VerifyAsync_MissingFingerprintKey_SkipsUpload()
    {
        // Arrange: Chuẩn bị chưa cấu hình khóa tạo dấu vân tay.
        // Act: Gọi VerifyAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không gửi ảnh ra ngoài.
        using var handler = new Handler(_ => throw new AssertFailedException("No VNPT calls expected."));
        using var client = new HttpClient(handler);
        using var images = Images();
        var result = await Provider(client, "").VerifyAsync(Guid.NewGuid(), images, default);
        Assert.AreEqual("DOCUMENT_FINGERPRINT_NOT_CONFIGURED", result.ErrorCode);
        Assert.IsNull(result.DocumentFingerprint);
    }
    [TestMethod]
    [DataRow("{\"message\":\"IDG-00000000\",\"object\":{\"ok\":false,\"error_code\":408}}", "PROVIDER_BUSINESS_ERROR", DisplayName = "UT360_07_VerifyAsync_InvalidIdgBody_RejectsSuccess")]
    [DataRow("{\"message\":\"IDG-00000000\",\"object\":{}}", "PROVIDER_UPLOAD_UNKNOWN", DisplayName = "UT360_08_VerifyAsync_InvalidIdgBody_RejectsSuccess")]
    [DataRow("{\"message\":\"IDG-99999999\",\"object\":{\"hash\":\"synthetic\"}}", "PROVIDER_BUSINESS_ERROR", DisplayName = "UT360_09_VerifyAsync_InvalidIdgBody_RejectsSuccess")]
    public async Task IdgEnvelopeAloneNeverProvesSuccess(string body, string error)
    {
        // Arrange: Chuẩn bị phản hồi IDG thiếu dữ liệu hoặc báo lỗi.
        // Act: Gọi VerifyAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả mã lỗi tương ứng và không duyệt.
        using var handler = new Handler(_=>Task.FromResult(Json(body))); using var client = new HttpClient(handler); using var images = Images();
        var result = await Provider(client).VerifyAsync(Guid.NewGuid(),images,default);
        Assert.AreEqual(error,result.ErrorCode); Assert.IsFalse(EkycVerdicts.AllPassed(result.Steps));
    }
    [TestMethod]
    [DataRow(401,"PROVIDER_AUTH_REQUIRED", DisplayName = "UT360_10_VerifyAsync_ProviderHttpError_ReportsInconclusive")]
    [DataRow(403,"PROVIDER_PERMISSION", DisplayName = "UT360_11_VerifyAsync_ProviderHttpError_ReportsInconclusive")]
    [DataRow(429,"PROVIDER_QUOTA", DisplayName = "UT360_12_VerifyAsync_ProviderHttpError_ReportsInconclusive")]
    [DataRow(500,"PROVIDER_UNAVAILABLE", DisplayName = "UT360_13_VerifyAsync_ProviderHttpError_ReportsInconclusive")]
    public async Task HttpFailuresAreSafeAndNeverPassed(int status, string code)
    {
        // Arrange: Chuẩn bị phản hồi HTTP lỗi từ nhà cung cấp.
        // Act: Gọi VerifyAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả mã lỗi quy định và không lộ phản hồi.
        using var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent("DO NOT EXPOSE RAW RESPONSE") }));
        using var client = new HttpClient(handler); using var images = Images();
        var result = await Provider(client).VerifyAsync(Guid.NewGuid(),images,default);
        Assert.AreEqual(code,result.ErrorCode); Assert.IsTrue(result.Steps.All(s => s.Status == "Inconclusive")); Assert.IsFalse(JsonSerializer.Serialize(result).Contains("RAW RESPONSE"));
    }
    [TestMethod]
    [DataRow("{\"success\":false,\"object\":{\"liveness\":\"success\"}}", DisplayName = "UT360_14_VerifyAsync_BusinessErrorWithHttpOk_RejectsSuccess")]
    [DataRow("{\"code\":999,\"object\":{\"msg\":\"MATCH\"}}", DisplayName = "UT360_15_VerifyAsync_BusinessErrorWithHttpOk_RejectsSuccess")]
    [DataRow("{\"messageFields\":[{\"fieldName\":\"token\"}],\"hash\":\"hash\"}", DisplayName = "UT360_16_VerifyAsync_BusinessErrorWithHttpOk_RejectsSuccess")]
    public async Task Http200BusinessErrorsAreNotSuccess(string body)
    {
        // Arrange: Chuẩn bị HTTP 200 nhưng nội dung báo lỗi nghiệp vụ.
        // Act: Gọi VerifyAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không đánh dấu xác minh thành công.
        using var handler = new Handler(_ => Task.FromResult(Json(body))); using var client = new HttpClient(handler); using var images = Images();
        var result = await Provider(client).VerifyAsync(Guid.NewGuid(),images,default); Assert.AreEqual("PROVIDER_BUSINESS_ERROR",result.ErrorCode);
    }
    [TestMethod]
    [TestCategory("UT360-17")]
    public async Task UT360_17_VerifyAsync_UnknownEvidence_StaysInconclusive()
    {
        // Arrange: Chuẩn bị thiếu hash hoặc định dạng kết quả chưa biết.
        // Act: Gọi VerifyAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không duyệt kết quả không đủ thông tin hay kết quả demo.
        Assert.AreEqual("Inconclusive",EkycVerdicts.Map("face-compare",JsonSerializer.SerializeToElement(new { score = 99.9 })));
        using var handler = new Handler(_ => Task.FromResult(Json("{}"))); using var client = new HttpClient(handler); using var images = Images();
        Assert.AreEqual("PROVIDER_UPLOAD_UNKNOWN",(await Provider(client).VerifyAsync(Guid.NewGuid(),images,default)).ErrorCode);
        var mock = await new MockEkycProvider().VerifyAsync(Guid.NewGuid(),images,default); Assert.IsTrue(mock.IsMock); Assert.IsTrue(mock.Steps.All(s => s.Status == "DemoOnly"));
    }
    [TestMethod]
    [TestCategory("UT360-18")]
    public async Task UT360_18_VerifyAsync_ProviderTimeout_ReturnsTimeout()
    {
        // Arrange: Chuẩn bị nhà cung cấp hết thời gian chờ.
        // Act: Gọi VerifyAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả mã hết thời gian chờ và không duyệt.
        using var handler = new Handler(_ => throw new TaskCanceledException()); using var client = new HttpClient(handler); using var images = Images();
        Assert.AreEqual("PROVIDER_TIMEOUT",(await Provider(client).VerifyAsync(Guid.NewGuid(),images,default)).ErrorCode);
    }
    private sealed class Handler(Func<HttpRequestMessage,Task<HttpResponseMessage>> respond) : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct) => respond(request);
    }
}
