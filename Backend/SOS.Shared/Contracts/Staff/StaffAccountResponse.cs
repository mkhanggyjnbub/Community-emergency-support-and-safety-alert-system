namespace SOS.Shared.Contracts.Staff;

public sealed class StaffAccountResponse
{
    public required Guid StaffId { get; init; }
    public required string StaffCode { get; init; }
    public required string Position { get; init; }
    public string? AssignedArea { get; init; }
    public Guid? CreatedByStaffId { get; init; }
    public required bool MustChangePassword { get; init; }
    public required string Email { get; init; }
    public string? PhoneNumber { get; init; }
    public required string FullName { get; init; }
    public string? AvatarUrl { get; init; }
    public required string Status { get; init; }
    public DateTime? EmailVerifiedAt { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required DateTime UpdatedAt { get; init; }
}
