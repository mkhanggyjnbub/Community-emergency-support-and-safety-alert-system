using SOS.BLL.DTOs.Evidence;
using SOS.DAL.Entities;

namespace SOS.BLL.Mappings;

internal static class EvidenceMappings
{
    public static EvidenceAccessStatusResponse ToAccessStatusResponse(
        this EvidencePassword? password,
        bool hasPin) => new(
            password?.IsEnabled == true && hasPin,
            hasPin,
            password?.LockedUntil);

    public static EvidenceResponse ToResponse(this Evidence evidence) => new(
        evidence.EvidenceId,
        evidence.EvidenceGroupId,
        evidence.VersionNumber,
        evidence.VersionStatus,
        evidence.SosRequestId,
        evidence.SosRequestId is null ? "MANUAL" : "SOS",
        evidence.EvidenceTitle,
        evidence.Description,
        evidence.Attachments
            .OrderBy(attachment => attachment.SortOrder)
            .Select(attachment => new EvidenceAttachmentResponse(
                attachment.EvidenceAttachmentId,
                attachment.MediaType,
                attachment.FileUrl,
                attachment.FileSizeBytes,
                attachment.CapturedAt,
                attachment.SortOrder,
                attachment.CreatedAt))
            .ToList(),
        evidence.CreatedAt);

    public static EvidenceResponse ToListResponse(this Evidence evidence)
    {
        var response = evidence.ToResponse();
        return response with
        {
            Attachments = response.Attachments
                .Select(attachment => attachment with { FileUrl = string.Empty })
                .ToList()
        };
    }
}
