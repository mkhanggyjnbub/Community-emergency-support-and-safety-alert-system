using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.Shared.Exceptions;

namespace SOS.DAL.ExternalServices.Cloudinary;

public sealed class CloudinaryRescueCompletionImageStorage(
    IOptions<CloudinaryOptions> options) : IRescueCompletionImageStorage
{
    private readonly TimeSpan uploadTimeout = TimeSpan.FromSeconds(options.Value.UploadTimeoutSeconds);
    private readonly CloudinaryDotNet.Cloudinary cloud = new(new Account(
        options.Value.CloudName,
        options.Value.ApiKey,
        options.Value.ApiSecret));

    public async Task<string> UploadAsync(
        string publicId,
        Stream content,
        string fileName,
        CancellationToken cancellationToken)
    {
        using var uploadCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        uploadCancellation.CancelAfter(uploadTimeout);

        ImageUploadResult result;
        try
        {
            result = await cloud.UploadAsync(new ImageUploadParams
            {
                File = new FileDescription(fileName, content),
                PublicId = publicId,
                Overwrite = false,
                Transformation = new Transformation().Width(1920).Height(1920).Crop("limit")
            }, uploadCancellation.Token);
        }
        catch (OperationCanceledException exception)
            when (!cancellationToken.IsCancellationRequested && uploadCancellation.IsCancellationRequested)
        {
            throw new ExternalServiceUnavailableException(
                "Completion image storage timed out. Please try again.", exception);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new ExternalServiceUnavailableException(
                "Completion image storage is unavailable. Please try again.", exception);
        }

        if (result.Error is not null || result.SecureUrl is null)
            throw new ExternalServiceUnavailableException(
                "Completion image storage is unavailable. Please try again.");
        return result.SecureUrl.ToString();
    }

    public async Task DeleteAsync(string publicId, CancellationToken cancellationToken)
    {
        var result = await cloud.DestroyAsync(new DeletionParams(publicId))
            .WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
        if (result.Error is not null)
            throw new InvalidOperationException("Rescue completion image cleanup failed.");
    }
}
