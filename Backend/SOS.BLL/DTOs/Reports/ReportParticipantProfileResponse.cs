namespace SOS.BLL.DTOs.Reports;
public sealed record ReportParticipantProfileResponse(Guid AccountId, string AccountType, string FullName,
    string? AvatarUrl, string Role, string? Address, bool? IsVerified, string Status);
