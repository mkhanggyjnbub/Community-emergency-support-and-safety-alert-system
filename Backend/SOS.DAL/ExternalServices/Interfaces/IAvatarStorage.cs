using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IAvatarStorage
{
    string? GetOwnedPublicId(string? avatarUrl, string ownerPrefix);

    Task DeleteAsync(string publicId, CancellationToken cancellationToken = default);

    Task<string> UploadAsync(
        string publicId,
        Stream content,
        string fileName,
        string? contentType,
        long fileSizeBytes,
        CancellationToken cancellationToken = default);
}
