using System;
using System.Threading;
using System.Threading.Tasks;
using SOS.DAL.Entities;

using System.Collections.Generic;

namespace SOS.DAL.Repositories.Interfaces;

public interface ICredibilityRepository
{
    Task<AppUser?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AppUser?> GetUserCredibilityWithHistoryAsync(Guid userId, int maxHistoryCount = 10, CancellationToken cancellationToken = default);
    Task<(List<CredibilityHistory> Items, int TotalCount)> GetPagedCredibilityHistoryAsync(
        Guid userId,
        int pageNumber,
        int pageSize,
        DateTime? fromDate,
        DateTime? toDate,
        string? searchReason,
        CancellationToken cancellationToken = default);

    Task<CredibilityHistory?> GetCredibilityHistoryByIdAsync(
        Guid historyId,
        CancellationToken cancellationToken = default);

    Task<bool> HasPendingRestoreRequestAsync(
        Guid requesterUserId,
        Guid credibilityHistoryId,
        CancellationToken cancellationToken = default);

    Task<PointRestoreRequest> AddRestoreRequestAsync(
        PointRestoreRequest request,
        CancellationToken cancellationToken = default);

    Task<(List<PointRestoreRequest> Items, int TotalCount)> GetPagedRestoreRequestsAsync(
        Guid? requesterUserId,
        string? status,
        int pageNumber,
        int pageSize,
        string staffRole,
        CancellationToken cancellationToken = default);

    Task<(List<(Guid UserId, string FullName, string Email, string Role, int RequestCount, int CredibilityCount)> Items, int TotalCount)> GetRestoreAccountsAsync(
        string staffRole, string? status, string? search, int pageNumber, int pageSize, CancellationToken cancellationToken);

    Task<PointRestoreRequest?> GetRestoreRequestByIdAsync(
        Guid restoreRequestId,
        string staffRole,
        CancellationToken cancellationToken = default);

    Task<PointRestoreRequest> ReviewRestoreRequestAsync(
        Guid restoreRequestId,
        Guid reviewerStaffId,
        string staffRole,
        string decision,
        int? restoredPoints,
        string reviewNote,
        string historyReason,
        DateTime reviewedAt,
        CancellationToken cancellationToken = default);

    Task<AppUser> UpdateUserCredibilityPointAsync(
        Guid targetUserId,
        int pointDelta,
        string reason,
        Guid? ruleId = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task<CredibilityCheckIn?> GetLatestCheckInAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<(CredibilityCheckIn CheckIn, int CredibilityScore)> CheckInAsync(
        Guid userId,
        DateOnly checkInDate,
        int rewardIntervalDays,
        int baseRewardPoints,
        int maximumStreakBonusPoints,
        int maximumScore,
        CancellationToken cancellationToken = default);
}
