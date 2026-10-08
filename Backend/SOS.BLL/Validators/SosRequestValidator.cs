using SOS.BLL.DTOs.SosRequests;

namespace SOS.BLL.Validators;

internal static class SosRequestValidator
{
    public static void ValidateCreate(Guid requesterUserId, CreateSosRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (requesterUserId == Guid.Empty)
            throw new ArgumentException(null, nameof(requesterUserId));
        if (request.ClientRequestId == Guid.Empty)
            throw new ArgumentException(null, nameof(request));
        if (string.IsNullOrWhiteSpace(request.MessageSnapshot))
            throw new ArgumentException(null, nameof(request));
    }
}
