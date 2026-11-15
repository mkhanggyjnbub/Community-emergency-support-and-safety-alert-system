namespace SOS.DAL.ExternalServices.Interfaces;

public interface IRescueCompletionImageStorage
{
    Task<string> UploadAsync(
        string publicId,
        Stream content,
        string fileName,
        CancellationToken cancellationToken);

    Task DeleteAsync(string publicId, CancellationToken cancellationToken);
}
