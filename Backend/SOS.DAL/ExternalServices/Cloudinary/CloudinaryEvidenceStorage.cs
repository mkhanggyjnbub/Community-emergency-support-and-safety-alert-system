using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Cloudinary;

public sealed partial class CloudinaryEvidenceStorage : IEvidenceFileStorage
{
    private const string AuthenticatedDeliveryType = "authenticated";
    private readonly CloudinaryDotNet.Cloudinary _cloudinary;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IHostEnvironment _environment;

    public CloudinaryEvidenceStorage(
        IOptions<CloudinaryOptions> options,
        IHttpClientFactory httpClientFactory,
        IHostEnvironment environment)
    {
        var settings = options.Value;
        _cloudinary = new CloudinaryDotNet.Cloudinary(
            new Account(settings.CloudName, settings.ApiKey, settings.ApiSecret));
        _cloudinary.Api.Secure = true;
        _httpClientFactory = httpClientFactory;
        _environment = environment;
    }

    public async Task<EvidenceStoredFile> UploadAsync(
        Guid userId,
        Stream content,
        string fileName,
        string? contentType,
        long fileSizeBytes,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var mediaType = ResolveMediaType(extension, contentType)
            ?? throw new ArgumentException(
                "Only JPG, PNG, WebP, HEIC, HEIF, M4A, AAC, MP3, WAV, and OGG files are supported.");

        await using var bufferedContent = new MemoryStream(
            fileSizeBytes is > 0 and <= int.MaxValue ? (int)fileSizeBytes : 0);
        await content.CopyToAsync(bufferedContent, cancellationToken);
        if (bufferedContent.Length != fileSizeBytes)
            throw new ArgumentException("The uploaded file size is invalid.");
        if (!HasValidSignature(bufferedContent.GetBuffer(), extension))
            throw new ArgumentException("The uploaded file content does not match its file extension.");
        bufferedContent.Position = 0;

        var assetKey = Guid.CreateVersion7().ToString("N");
        var publicId = BuildPublicId(userId, assetKey);
        var description = new FileDescription(fileName, bufferedContent);

        UploadResult result = mediaType == "image"
            ? await _cloudinary.UploadAsync(
                new ImageUploadParams
                {
                    File = description,
                    PublicId = publicId,
                    Type = AuthenticatedDeliveryType,
                    Overwrite = false,
                    UseFilename = false,
                    UniqueFilename = false
                },
                cancellationToken)
            : await _cloudinary.UploadAsync(
                new VideoUploadParams
                {
                    File = description,
                    PublicId = publicId,
                    Type = AuthenticatedDeliveryType,
                    Overwrite = false,
                    UseFilename = false,
                    UniqueFilename = false
                },
                cancellationToken);

        if (result.Error is not null)
            throw new InvalidOperationException(result.Error.Message);
        if (string.IsNullOrWhiteSpace(result.Format))
            throw new InvalidOperationException("Cloudinary did not return a file format.");

        return new EvidenceStoredFile(
            $"{assetKey}.{result.Format.ToLowerInvariant()}",
            result.Bytes,
            mediaType);
    }

    public async Task<EvidenceFileContent?> DownloadAsync(
        Guid userId,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        if (!EvidenceFileNamePattern().IsMatch(fileName))
            throw new ArgumentException("Invalid evidence file name.");

        var legacyPath = Path.Combine(
            _environment.ContentRootPath,
            "App_Data",
            "evidence",
            userId.ToString("N"),
            fileName);
        if (File.Exists(legacyPath))
        {
            return new EvidenceFileContent(
                await File.ReadAllBytesAsync(legacyPath, cancellationToken),
                ResolveContentType(Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant()));
        }

        var (signedUrl, fallbackContentType) = CreateSignedUrl(userId, fileName);
        var client = _httpClientFactory.CreateClient("CloudinaryEvidence");
        using var response = await client.GetAsync(signedUrl, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(
                $"Cloudinary returned HTTP {(int)response.StatusCode}.");

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var responseContentType = response.Content.Headers.ContentType?.MediaType;
        return new EvidenceFileContent(bytes, responseContentType ?? fallbackContentType);
    }

    public async Task DeleteAsync(
        Guid userId,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var match = EvidenceFileNamePattern().Match(fileName);
        if (!match.Success) throw new ArgumentException("Invalid evidence file name.");

        var legacyPath = Path.Combine(
            _environment.ContentRootPath,
            "App_Data",
            "evidence",
            userId.ToString("N"),
            fileName);
        if (File.Exists(legacyPath))
        {
            File.Delete(legacyPath);
            return;
        }

        var format = match.Groups["format"].Value.ToLowerInvariant();
        var mediaType = ResolveMediaType(format, null)
            ?? throw new ArgumentException("Unsupported evidence file format.");
        var publicId = BuildPublicId(userId, match.Groups["assetKey"].Value);
        var result = await _cloudinary.DestroyAsync(
            new DeletionParams(publicId)
            {
                Type = AuthenticatedDeliveryType,
                ResourceType = mediaType == "image"
                    ? ResourceType.Image
                    : ResourceType.Video,
                Invalidate = true
            });
        if (result.Error is not null)
            throw new InvalidOperationException(result.Error.Message);
    }

    private (string Url, string ContentType) CreateSignedUrl(Guid userId, string fileName)
    {
        var match = EvidenceFileNamePattern().Match(fileName);
        if (!match.Success) throw new ArgumentException("Invalid evidence file name.");

        var assetKey = match.Groups["assetKey"].Value;
        var format = match.Groups["format"].Value.ToLowerInvariant();
        var mediaType = ResolveMediaType(format, null)
            ?? throw new ArgumentException("Unsupported evidence file format.");
        var publicId = BuildPublicId(userId, assetKey);
        var url = mediaType == "image"
            ? _cloudinary.Api.UrlImgUp.Clone()
            : _cloudinary.Api.UrlVideoUp.Clone();

        var signedUrl = url
            .Secure(true)
            .Signed(true)
            .Type(AuthenticatedDeliveryType)
            .Format(format)
            .BuildUrl(publicId);
        return (signedUrl, ResolveContentType(format));
    }

    private static string BuildPublicId(Guid userId, string assetKey) =>
        $"sos/evidence/{userId:N}/{assetKey}";

    private static string? ResolveMediaType(string extension, string? contentType)
    {
        var normalized = extension.TrimStart('.').ToLowerInvariant();
        if (normalized is "jpg" or "jpeg" or "png" or "webp" or "heic" or "heif")
            return IsGenericContentType(contentType)
                || contentType!.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                ? "image"
                : null;
        if (normalized is "m4a" or "mp4" or "aac" or "mp3" or "wav" or "ogg")
            return IsGenericContentType(contentType)
                || contentType!.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
                || string.Equals(contentType, "application/ogg", StringComparison.OrdinalIgnoreCase)
                    ? "audio"
                    : null;
        return null;
    }

    private static bool IsGenericContentType(string? contentType) =>
        string.IsNullOrWhiteSpace(contentType)
        || string.Equals(contentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase);

    private static bool HasValidSignature(byte[] bytes, string extension)
    {
        if (bytes.Length < 16) return false;
        var normalized = extension.TrimStart('.').ToLowerInvariant();
        return normalized switch
        {
            "jpg" or "jpeg" => bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            "png" => bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            "webp" => HeaderText(bytes, 0, 4) == "RIFF" && HeaderText(bytes, 8, 4) == "WEBP",
            "heic" or "heif" => HeaderText(bytes, 4, 4) == "ftyp",
            "m4a" or "mp4" => HeaderText(bytes, 4, 4) == "ftyp",
            "mp3" => HeaderText(bytes, 0, 3) == "ID3"
                || (bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0),
            "aac" => bytes[0] == 0xFF && (bytes[1] == 0xF1 || bytes[1] == 0xF9),
            "wav" => HeaderText(bytes, 0, 4) == "RIFF" && HeaderText(bytes, 8, 4) == "WAVE",
            "ogg" => HeaderText(bytes, 0, 4) == "OggS",
            _ => false
        };
    }

    private static string ResolveContentType(string format) => format switch
    {
        "jpg" or "jpeg" => "image/jpeg",
        "png" => "image/png",
        "webp" => "image/webp",
        "heic" => "image/heic",
        "heif" => "image/heif",
        "m4a" or "mp4" => "audio/mp4",
        "aac" => "audio/aac",
        "mp3" => "audio/mpeg",
        "wav" => "audio/wav",
        "ogg" => "audio/ogg",
        _ => "application/octet-stream"
    };

    private static string HeaderText(byte[] header, int offset, int count) =>
        Encoding.ASCII.GetString(header, offset, count);

    [GeneratedRegex("^(?<assetKey>[0-9a-f]{32})\\.(?<format>[a-z0-9]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex EvidenceFileNamePattern();
}
