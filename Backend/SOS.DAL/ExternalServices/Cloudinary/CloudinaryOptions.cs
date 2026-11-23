namespace SOS.DAL.ExternalServices.Cloudinary;

public sealed class CloudinaryOptions
{
    public const string SectionName = "Cloudinary";

    public string CloudName { get; init; } = string.Empty;
    public string ApiKey { get; init; } = string.Empty;
    public string ApiSecret { get; init; } = string.Empty;
    public int UploadTimeoutSeconds { get; init; } = 30;
}
