namespace SOS.DAL.Repositories.Models;
public sealed record ReportParticipantData(Guid Id, string AccountType, string FullName, string? AvatarUrl,
    string Role, string? Address, bool? IsVerified, string Status);
