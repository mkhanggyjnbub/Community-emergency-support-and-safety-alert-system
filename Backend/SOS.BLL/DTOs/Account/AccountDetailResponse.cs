using System;

namespace SOS.BLL.DTOs.Account;

using SOS.BLL.DTOs.SupporterPerformance;

public class AccountDetailResponse
{
    public Guid Id { get; set; }
    public string AccountType { get; set; } = null!;
    public string Code { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string? PhoneNumber { get; set; }
    public string Role { get; set; } = null!;
    public string Status { get; set; } = null!;
    public bool CanRestoreRegistration { get; set; }
    public string? AvatarUrl { get; set; }
    public DateTime JoinedAt { get; set; }

    // User specific fields
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Address { get; set; }

    // Staff specific fields
    public string? AssignedArea { get; set; }

    // EKYC Info
    public bool HasEkyc { get; set; }
    public string? EkycStatus { get; set; }
    public string? EkycDocumentReference { get; set; }
    public DateTime? EkycSubmittedAt { get; set; }

    // Performance Info (User/Supporter)
    public int? CredibilityScore { get; set; }
    public int? SupportPoints { get; set; }
    public int? TasksDone { get; set; }
    public int? TasksResolved { get; set; }
    public decimal? AvgResponseSeconds { get; set; }
    public string? SupporterStatus { get; set; }
    public SupporterLifecycleSummaryDto? SupporterLifecycle { get; set; }
}
