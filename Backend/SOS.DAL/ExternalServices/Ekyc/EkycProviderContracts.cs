using System.Security.Cryptography;
using System.Text.Json.Serialization;
namespace SOS.DAL.ExternalServices.Ekyc;
public sealed record EkycImage(byte[] Content, string FileName, string ContentType);
public sealed class EkycImages(EkycImage front, EkycImage back, EkycImage selfie) : IDisposable
{
    public EkycImage Front { get; } = front;
    public EkycImage Back { get; } = back;
    public EkycImage Selfie { get; } = selfie;
    public void Dispose() { CryptographicOperations.ZeroMemory(Front.Content); CryptographicOperations.ZeroMemory(Back.Content); CryptographicOperations.ZeroMemory(Selfie.Content); }
}
public sealed record EkycStepResult(string Name, string Status, string? ErrorCode = null);
public sealed record EkycProviderResult(bool IsMock, IReadOnlyList<EkycStepResult> Steps, string? ErrorCode = null)
{
    [JsonIgnore]
    public byte[]? DocumentFingerprint { get; init; }
}
public sealed class EkycStateException(string message) : Exception(message);
public interface IEkycProvider
{
    string Mode { get; }
    Task<EkycProviderResult> VerifyAsync(Guid sessionId, EkycImages images, CancellationToken cancellationToken);
}
public sealed class EkycOptions
{
    public string Provider { get; set; } = "Mock";
    public int AttemptsPerDay { get; set; } = 3;
    public int CooldownSeconds { get; set; } = 60;
    public string DocumentHmacKey { get; set; } = "";
}
public sealed class VnptEkycOptions
{
    public string BaseUrl { get; set; } = "https://api.idg.vnpt.vn/";
    public string TokenId { get; set; } = "";
    public string TokenKey { get; set; } = "";
    public string AccessToken { get; set; } = "";
    public string MacAddress { get; set; } = "";
    public string UploadPath { get; set; } = "file-service/addFile";
    public string OcrPath { get; set; } = "ai/v1/ocr/id";
    public string CardLivenessPath { get; set; } = "ai/v1/card/liveness";
    public string FaceLivenessPath { get; set; } = "ai/v1/face/liveness";
    public string FaceComparePath { get; set; } = "ai/v1/face/compare";
}
