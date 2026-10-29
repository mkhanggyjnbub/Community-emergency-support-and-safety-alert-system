using System.Net;
using System.Text;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Cloudinary;

public sealed class CloudinaryDangerZoneImageStorage : IDangerZoneImageStorage
{
    private const string AuthenticatedDeliveryType = "authenticated";
    private readonly CloudinaryDotNet.Cloudinary _cloudinary;
    private readonly IHttpClientFactory _httpClientFactory;

    public CloudinaryDangerZoneImageStorage(
        IOptions<CloudinaryOptions> options,
        IHttpClientFactory httpClientFactory)
    {
        var settings = options.Value;
        _cloudinary = new CloudinaryDotNet.Cloudinary(
            new Account(settings.CloudName, settings.ApiKey, settings.ApiSecret));
        _cloudinary.Api.Secure = true;
        _httpClientFactory = httpClientFactory;
    }

    public async Task UploadAsync(
        Guid zoneId,
        Stream content,
        string fileName,
        string? contentType,
        long fileSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (fileSizeBytes is <= 0 or > 10 * 1024 * 1024)
            throw new ArgumentException("The danger zone image must be no larger than 10 MB.");
        var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        if (extension is not ("jpg" or "jpeg" or "png" or "webp")
            || contentType is null
            || !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only JPG, PNG and WebP danger zone images are supported.");

        await using var buffer = new MemoryStream((int)fileSizeBytes);
        await content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length != fileSizeBytes)
            throw new ArgumentException("The uploaded image size is invalid.");
        if (!HasValidSignature(buffer.GetBuffer(), extension))
            throw new ArgumentException("The uploaded file content does not match its image extension.");
        buffer.Position = 0;
        var result = await _cloudinary.UploadAsync(
            new ImageUploadParams
            {
                File = new FileDescription(fileName, buffer),
                PublicId = PublicId(zoneId),
                Type = AuthenticatedDeliveryType,
                Overwrite = true,
                Invalidate = true,
                Format = "jpg"
            },
            cancellationToken);
        if (result.Error is not null)
            throw new InvalidOperationException(result.Error.Message);
    }

    public async Task<EvidenceFileContent?> DownloadAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default)
    {
        var url = _cloudinary.Api.UrlImgUp.Clone()
            .Secure(true)
            .Signed(true)
            .Type(AuthenticatedDeliveryType)
            .Format("jpg")
            .BuildUrl(PublicId(zoneId));
        var client = _httpClientFactory.CreateClient("CloudinaryDangerZone");
        using var response = await client.GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Cloudinary returned HTTP {(int)response.StatusCode}.");
        return new EvidenceFileContent(
            await response.Content.ReadAsByteArrayAsync(cancellationToken),
            response.Content.Headers.ContentType?.MediaType ?? "image/jpeg");
    }

    public async Task DeleteAsync(Guid zoneId, CancellationToken cancellationToken = default)
    {
        var result = await _cloudinary.DestroyAsync(
            new DeletionParams(PublicId(zoneId))
            {
                Type = AuthenticatedDeliveryType,
                ResourceType = ResourceType.Image,
                Invalidate = true
            });
        if (result.Error is not null)
            throw new InvalidOperationException(result.Error.Message);
    }

    private static string PublicId(Guid zoneId) => $"sos/danger-zones/{zoneId:N}";

    private static bool HasValidSignature(byte[] bytes, string extension)
    {
        if (bytes.Length < 12) return false;
        return extension switch
        {
            "jpg" or "jpeg" => bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            "png" => bytes.AsSpan(0, 8).SequenceEqual(
                new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            "webp" => Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF"
                && Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP",
            _ => false
        };
    }
}
