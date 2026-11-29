using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace SOS.DAL.ExternalServices.Ekyc;

// Adapted from vnpt-ekyc-fullstack. Observed v1 mapping is provisional, not a tenant specification.
public sealed class VnptEkycProvider(HttpClient http, IOptions<VnptEkycOptions> options,
    IOptions<EkycOptions> ekycOptions, ILogger<VnptEkycProvider>? logger = null) : IEkycProvider
{
    public string Mode => "VNPT";
    private readonly VnptEkycOptions config = options.Value;
    public async Task<EkycProviderResult> VerifyAsync(Guid sessionId, EkycImages images, CancellationToken ct)
    {
        var steps = new List<EkycStepResult>();
        var documentKey = new byte[SHA256.HashSizeInBytes];
        try {
            if (!Convert.TryFromBase64String(ekycOptions.Value.DocumentHmacKey ?? "", documentKey, out var keyLength)
                || keyLength != documentKey.Length)
                throw new VnptFailure("DOCUMENT_FINGERPRINT_NOT_CONFIGURED");

            byte[]? documentFingerprint = null;
            var session = $"sos-{sessionId:N}";
            string? blocked = null;
            var front = await UploadAsync(images.Front, ct);
            var back = await UploadAsync(images.Back, ct);
            var selfie = await UploadAsync(images.Selfie, ct);
            await Step("card-front-liveness", config.CardLivenessPath, new() { ["img"] = front, ["crop_param"] = "0,0" });
            await Step("card-back-liveness", config.CardLivenessPath, new() { ["img"] = back, ["crop_param"] = "0,0" });
            await Step("ocr", config.OcrPath, new() { ["img_front"] = front, ["img_back"] = back, ["step_id"] = 0, ["validate_postcode"] = false, ["crop_param"] = "0,0" });
            await Step("face-liveness", config.FaceLivenessPath, new() { ["img"] = selfie });
            await Step("face-compare", config.FaceComparePath, new() { ["img_front"] = front, ["img_face"] = selfie });
            async Task Step(string name, string path, Dictionary<string, object?> payload) {
                if (blocked != null) { steps.Add(new(name,"Inconclusive",blocked)); return; }
                // The JSON token is an opaque session nonce. Never put the Bearer token in JSON.
                payload["client_session"] = session; payload["token"] = session;
                try {
                    var response = await PostAsync(path, JsonContent.Create(payload), ct);
                    if (name == "ocr")
                    {
                        var number = EkycVerdicts.Text(EkycVerdicts.Object(response), "id")?.Trim();
                        if (number is not { Length: 12 } || !number.All(char.IsAsciiDigit))
                        {
                            steps.Add(new(name, "Inconclusive", "DOCUMENT_NUMBER_UNAVAILABLE"));
                            return;
                        }

                        documentFingerprint = HashDocumentNumber(number, documentKey);
                    }
                    steps.Add(new(name, EkycVerdicts.Map(name, response)));
                }
                catch (VnptFailure e) {
                    steps.Add(new(name, "Inconclusive", e.Code));
                    if (e.Code is "PROVIDER_AUTH_REQUIRED" or "PROVIDER_PERMISSION" or "PROVIDER_QUOTA" or "PROVIDER_TIMEOUT" or "PROVIDER_UNAVAILABLE") blocked = e.Code;
                }
            }
            return new(false, steps, steps.FirstOrDefault(s => s.ErrorCode != null)?.ErrorCode)
            {
                DocumentFingerprint = EkycVerdicts.AllPassed(steps) ? documentFingerprint : null
            };
        }
        catch (VnptFailure e) {
            return new(false, EkycVerdicts.StepNames.Select(n => new EkycStepResult(n, "Inconclusive", e.Code)).ToArray(), e.Code);
        }
        finally { CryptographicOperations.ZeroMemory(documentKey); }
    }

    private static byte[] HashDocumentNumber(string number, byte[] key)
    {
        var prefix = "sos:ekyc:vn:cccd:v1:"u8;
        Span<byte> input = stackalloc byte[prefix.Length + number.Length];
        prefix.CopyTo(input);
        Encoding.ASCII.GetBytes(number.AsSpan(), input[prefix.Length..]);
        try { return HMACSHA256.HashData(key, input); }
        finally { CryptographicOperations.ZeroMemory(input); }
    }
    internal async Task<string> UploadAsync(EkycImage image, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(image.Content); bytes.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
        form.Add(bytes, "file", image.FileName); form.Add(new StringContent(image.FileName), "title"); form.Add(new StringContent("ekyc"), "description");
        var result = await PostAsync(config.UploadPath, form, ct);
        var obj = EkycVerdicts.Object(result);
        var hash = EkycVerdicts.Text(obj, "hash") ?? EkycVerdicts.Text(result, "hash") ?? EkycVerdicts.Text(obj, "fileId");
        if (string.IsNullOrWhiteSpace(hash) || hash.Length > 2048) throw new VnptFailure("PROVIDER_UPLOAD_UNKNOWN");
        return hash;
    }
    internal async Task<JsonElement> PostAsync(string path, HttpContent body, CancellationToken ct)
    {
        using (body) {
            if (!Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != "https" || baseUri.UserInfo.Length != 0 || baseUri.Query.Length != 0 || baseUri.Fragment.Length != 0
                || string.IsNullOrWhiteSpace(path) || path.StartsWith('/') || path.Contains("..", StringComparison.Ordinal)
                || path.Contains('?') || path.Contains('#') || Uri.TryCreate(path, UriKind.Absolute, out _)) throw new VnptFailure("PROVIDER_CONFIGURATION");
            var token = config.AccessToken.Trim(); if (token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) token = token[7..].Trim();
            if (token.Length == 0 || string.IsNullOrWhiteSpace(config.TokenId) || string.IsNullOrWhiteSpace(config.TokenKey)) throw new VnptFailure("PROVIDER_NOT_CONFIGURED");
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, path)) { Content = body };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.TryAddWithoutValidation("Token-id", config.TokenId); request.Headers.TryAddWithoutValidation("Token-key", config.TokenKey);
            if (!string.IsNullOrWhiteSpace(config.MacAddress)) request.Headers.TryAddWithoutValidation("mac-address", config.MacAddress);
            try {
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!response.IsSuccessStatusCode) {
                    logger?.LogWarning("VNPT operation {Operation} returned HTTP {StatusCode}.", Operation(path), (int)response.StatusCode);
                    throw new VnptFailure(response.StatusCode switch {
                    HttpStatusCode.Unauthorized => "PROVIDER_AUTH_REQUIRED", HttpStatusCode.Forbidden => "PROVIDER_PERMISSION",
                    HttpStatusCode.TooManyRequests => "PROVIDER_QUOTA", HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => "PROVIDER_TIMEOUT",
                    _ => (int)response.StatusCode >= 500 ? "PROVIDER_UNAVAILABLE" : "PROVIDER_REJECTED_REQUEST" });
                }
                if (response.Content.Headers.ContentLength > 2 * 1024 * 1024) throw new VnptFailure("PROVIDER_RESPONSE_UNKNOWN");
                using var buffer = new MemoryStream(); await using var stream = await response.Content.ReadAsStreamAsync(ct);
                var chunk = new byte[8192]; int read;
                while ((read = await stream.ReadAsync(chunk, ct)) > 0) {
                    if (buffer.Length + read > 2 * 1024 * 1024) throw new VnptFailure("PROVIDER_RESPONSE_UNKNOWN");
                    await buffer.WriteAsync(chunk.AsMemory(0, read), ct);
                }
                buffer.Position = 0; using var json = await JsonDocument.ParseAsync(buffer, new JsonDocumentOptions { MaxDepth = 32 }, ct);
                if (HasBusinessError(json.RootElement) || HasBusinessError(EkycVerdicts.Object(json.RootElement))) {
                    // Allowlisted diagnostic codes only: never log response bodies, hashes or OCR.
                    var message = EkycVerdicts.Text(json.RootElement, "message");
                    var safeCode = message != null && System.Text.RegularExpressions.Regex.IsMatch(message, @"\AIDG-\d{8}\z") ? message : "unknown";
                    logger?.LogWarning("VNPT operation {Operation} returned an unrecognized/business error code {ProviderCode}.", Operation(path), safeCode);
                    throw new VnptFailure("PROVIDER_BUSINESS_ERROR");
                }
                return json.RootElement.Clone();
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new VnptFailure("PROVIDER_TIMEOUT"); }
            catch (HttpRequestException) { throw new VnptFailure("PROVIDER_UNAVAILABLE"); }
            catch (JsonException) { throw new VnptFailure("PROVIDER_RESPONSE_UNKNOWN"); }
        }
    }
    private string Operation(string path) => path == config.UploadPath ? "upload" : path == config.OcrPath ? "ocr"
        : path == config.CardLivenessPath ? "card-liveness" : path == config.FaceLivenessPath ? "face-liveness" : "face-compare";
    private static bool HasBusinessError(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return true;
        if (root.TryGetProperty("messageFields", out var fields) &&
            (fields.ValueKind == JsonValueKind.Array && fields.GetArrayLength() > 0 || fields.ValueKind == JsonValueKind.Object && fields.EnumerateObject().Any())) return true;
        if (root.TryGetProperty("ok", out var ok) && ok.ValueKind != JsonValueKind.True) return true;
        if (root.TryGetProperty("success", out var success) && success.ValueKind != JsonValueKind.True) return true;
        foreach (var key in new[] { "error", "errorCode", "error_code", "code" }) {
            if (!root.TryGetProperty(key, out var code) || code.ValueKind is JsonValueKind.Null or JsonValueKind.False) continue;
            var value = code.ToString().Trim(); if (value is not ("" or "0" or "200" or "SUCCESS" or "success")) return true;
        }
        var message = EkycVerdicts.Text(root, "message")?.Trim();
        if (!string.IsNullOrEmpty(message) && !new[] { "success", "ok", "successful", "IDG-00000000" }.Contains(message, StringComparer.OrdinalIgnoreCase)) return true;
        // IDG-00000000 is only a recognized envelope, not an identity verdict.
        // Upload still requires a hash; every check still requires its own known payload.
        return new[] { "error", "failed", "failure", "unauthorized", "forbidden", "invalid" }.Any(s =>
            string.Equals(message, s, StringComparison.OrdinalIgnoreCase) || string.Equals(EkycVerdicts.Text(root, "status"), s, StringComparison.OrdinalIgnoreCase));
    }
    internal sealed class VnptFailure(string code) : Exception(code) { public string Code { get; } = code; }
}
