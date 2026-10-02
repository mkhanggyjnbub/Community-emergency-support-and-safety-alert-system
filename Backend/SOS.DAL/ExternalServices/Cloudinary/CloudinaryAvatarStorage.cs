using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Cloudinary;

public sealed class CloudinaryAvatarStorage : IAvatarStorage
{
    private readonly CloudinaryDotNet.Cloudinary _cloudinary;

    public CloudinaryAvatarStorage(IOptions<CloudinaryOptions> options)
    {
        var settings = options.Value;
        _cloudinary = new CloudinaryDotNet.Cloudinary(
            new Account(settings.CloudName, settings.ApiKey, settings.ApiSecret));
    }

    public async Task<string> UploadAsync(
        string publicId,
        Stream content,
        string fileName,
        string? contentType,
        long fileSizeBytes,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        
        await using var bufferedContent = new MemoryStream(
            fileSizeBytes is > 0 and <= int.MaxValue ? (int)fileSizeBytes : 0);
        await content.CopyToAsync(bufferedContent, cancellationToken);
        bufferedContent.Position = 0;

        var description = new FileDescription(fileName, bufferedContent);

        var result = await _cloudinary.UploadAsync(
            new ImageUploadParams
            {
                File = description,
                PublicId = publicId,
                Overwrite = true, // We can overwrite the old avatar
                Transformation = new Transformation().Width(400).Height(400).Crop("fill").Gravity("face") // Optimize for avatars
            },
            cancellationToken);

        if (result.Error is not null)
            throw new System.InvalidOperationException(result.Error.Message);

        return result.SecureUrl.ToString();
    }
}
