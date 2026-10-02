using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IAvatarStorage
{
    Task<string> UploadAsync(
        string publicId,
        Stream content,
        string fileName,
        string? contentType,
        long fileSizeBytes,
        CancellationToken cancellationToken = default);
}
