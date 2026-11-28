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
    private readonly string _cloudName;

    public CloudinaryAvatarStorage(IOptions<CloudinaryOptions> options)
    {
        var settings = options.Value;
        _cloudName = settings.CloudName;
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
        try
        {
            var result = await _cloudinary.UploadAsync(new ImageUploadParams
            {
                File = new FileDescription(fileName, content), PublicId = publicId, Overwrite = false,
                Transformation = new Transformation().Width(400).Height(400).Crop("fill").Gravity("face")
            }, cancellationToken);
            if (result.Error is not null || result.SecureUrl is null) throw new SOS.DAL.Exceptions.AvatarStorageException();
            return result.SecureUrl.ToString();
        }
        catch (OperationCanceledException) { throw; }
        catch (SOS.DAL.Exceptions.AvatarStorageException) { throw; }
        catch (Exception exception) { throw new SOS.DAL.Exceptions.AvatarStorageException(exception); }
    }
    public string? GetOwnedPublicId(string? avatarUrl, string ownerPrefix)
    {
        if (!Uri.TryCreate(avatarUrl, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "res.cloudinary.com"
            || !uri.IsDefaultPort || uri.UserInfo.Length != 0) return null;
        // Only recognize the exact delivery format and unique IDs created by this app.
        var match = System.Text.RegularExpressions.Regex.Match(uri.AbsolutePath,
            @"^/" + System.Text.RegularExpressions.Regex.Escape(_cloudName)
            + @"/image/upload/(?:v[0-9]+/)?(?<id>"
            + System.Text.RegularExpressions.Regex.Escape(ownerPrefix)
            + @"[0-9a-f]{32})\.(?:png|jpg|jpeg)$");
        return match.Success ? match.Groups["id"].Value : null;
    }

    public async Task DeleteAsync(string publicId, CancellationToken cancellationToken = default)
    {
        var result = await _cloudinary.DestroyAsync(new DeletionParams(publicId)).WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
        if (result.Error is not null) throw new SOS.DAL.Exceptions.AvatarStorageException();
    }
}
