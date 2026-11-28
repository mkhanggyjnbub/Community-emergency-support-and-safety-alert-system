using System;
using System.Threading;
using System.Threading.Tasks;
using SOS.BLL.DTOs.Credibility;

namespace SOS.BLL.Services.Interfaces;

public interface ICredibilityService
{
    Task<CredibilityResponseDto> GetCurrentCredibilityAsync(
        Guid currentUserId,
        string currentUserRole,
        CredibilityRequestDto request,
        CancellationToken cancellationToken = default);

    Task<CredibilityHistoryListResponseDto> GetCredibilityHistoryAsync(
        Guid currentUserId,
        string currentUserRole,
        CredibilityHistoryRequestDto request,
        CancellationToken cancellationToken = default);

    Task<CredibilityResponseDto> UpdateCredibilityPointAsync(
        Guid currentUserId,
        string currentUserRole,
        UpdateCredibilityRequestDto request,
        CancellationToken cancellationToken = default);

    Task<CredibilityRestoreRequestResponseDto> CreateRestoreRequestAsync(
        Guid currentUserId,
        string currentUserRole,
        CreateCredibilityRestoreRequestDto request,
        CancellationToken cancellationToken = default);

    Task<CredibilityRestoreAccountsResponseDto> GetRestoreAccountsAsync(string role, string? status, string? search, int pageNumber, int pageSize, CancellationToken cancellationToken);

    Task<CredibilityRestoreRequestListItemDto> GetRestoreRequestAsync(string role, Guid restoreRequestId, CancellationToken cancellationToken);

    Task<CredibilityRestoreRequestListResponseDto> GetRestoreRequestsAsync(
        string currentUserRole,
        CredibilityRestoreRequestListRequestDto request,
        CancellationToken cancellationToken = default);

    Task<CredibilityRestoreRequestListItemDto> ReviewRestoreRequestAsync(
        Guid reviewerStaffId,
        string currentUserRole,
        Guid restoreRequestId,
        ReviewCredibilityRestoreRequestDto request,
        CancellationToken cancellationToken = default);

    Task<CredibilityCheckInDto> GetCheckInStatusAsync(
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default);

    Task<CredibilityCheckInDto> CheckInAsync(
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default);
}
