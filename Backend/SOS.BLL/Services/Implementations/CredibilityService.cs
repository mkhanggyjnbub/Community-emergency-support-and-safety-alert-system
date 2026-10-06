using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class CredibilityService : ICredibilityService
{
    private readonly ICredibilityRepository _credibilityRepository;

    public CredibilityService(ICredibilityRepository credibilityRepository)
    {
        _credibilityRepository = credibilityRepository;
    }

    public async Task<CredibilityResponseDto> GetCurrentCredibilityAsync(
        Guid currentUserId,
        string currentUserRole,
        CredibilityRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var isAdminOrStaff = string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Administrator", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Staff", StringComparison.OrdinalIgnoreCase);

        var targetUserId = currentUserId;

        if (request.TargetUserId.HasValue && request.TargetUserId.Value != Guid.Empty && request.TargetUserId.Value != currentUserId)
        {
            if (!isAdminOrStaff)
            {
                throw new UnauthorizedAccessException("Only Administrators or Staff can view credibility scores of other users.");
            }
            targetUserId = request.TargetUserId.Value;
        }

        var user = await _credibilityRepository.GetUserCredibilityWithHistoryAsync(targetUserId, 10, cancellationToken);
        if (user is null)
        {
            throw new KeyNotFoundException($"User with ID '{targetUserId}' was not found.");
        }

        var credibilityStatus = CalculateCredibilityStatus(user.CredibilityScore);

        var histories = user.CredibilityHistories
            .Select(h => new CredibilityHistoryDto(
                HistoryId: h.HistoryId,
                PointDelta: h.PointDelta,
                BalanceAfter: h.BalanceAfter,
                Reason: h.Reason ?? string.Empty,
                CreatedAt: h.CreatedAt
            ))
            .ToList();

        return new CredibilityResponseDto(
            UserId: user.AppUserId,
            FullName: user.FullName,
            Email: user.Email,
            UserType: user.UserType,
            CredibilityScore: user.CredibilityScore,
            CredibilityStatus: credibilityStatus,
            RecentHistories: histories
        );
    }

    public async Task<CredibilityHistoryListResponseDto> GetCredibilityHistoryAsync(
        Guid currentUserId,
        string currentUserRole,
        CredibilityHistoryRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var isElevatedRole = string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Administrator", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Staff", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Dispatcher", StringComparison.OrdinalIgnoreCase);

        var targetUserId = currentUserId;

        if (request.TargetUserId.HasValue && request.TargetUserId.Value != Guid.Empty && request.TargetUserId.Value != currentUserId)
        {
            if (!isElevatedRole)
            {
                throw new UnauthorizedAccessException("Only Administrators, Staff, or Dispatchers can view credibility history of other users.");
            }
            targetUserId = request.TargetUserId.Value;
        }

        var user = await _credibilityRepository.GetUserByIdAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            throw new KeyNotFoundException($"User with ID '{targetUserId}' was not found.");
        }

        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize is < 1 or > 100 ? 10 : request.PageSize;

        var (items, totalCount) = await _credibilityRepository.GetPagedCredibilityHistoryAsync(
            targetUserId,
            pageNumber,
            pageSize,
            request.FromDate,
            request.ToDate,
            request.SearchReason,
            cancellationToken);

        var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

        var mappedItems = items
            .Select(h => new CredibilityHistoryDto(
                HistoryId: h.HistoryId,
                PointDelta: h.PointDelta,
                BalanceAfter: h.BalanceAfter,
                Reason: h.Reason ?? string.Empty,
                CreatedAt: h.CreatedAt
            ))
            .ToList();

        return new CredibilityHistoryListResponseDto(
            UserId: user.AppUserId,
            FullName: user.FullName,
            Email: user.Email,
            TotalItems: totalCount,
            PageNumber: pageNumber,
            PageSize: pageSize,
            TotalPages: totalPages,
            Items: mappedItems
        );
    }

    public async Task<CredibilityResponseDto> UpdateCredibilityPointAsync(
        Guid currentUserId,
        string currentUserRole,
        UpdateCredibilityRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var isAdminOrStaff = string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Administrator", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Staff", StringComparison.OrdinalIgnoreCase);

        if (!isAdminOrStaff)
        {
            throw new UnauthorizedAccessException("Only Administrators or Staff can update user credibility points.");
        }

        if (request.TargetUserId == Guid.Empty)
        {
            throw new ArgumentException("TargetUserId cannot be empty.", nameof(request));
        }

        if (request.PointDelta == 0)
        {
            throw new ArgumentException("PointDelta must be non-zero.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new ArgumentException("Reason for updating credibility point is required.", nameof(request));
        }

        var updatedUser = await _credibilityRepository.UpdateUserCredibilityPointAsync(
            request.TargetUserId,
            request.PointDelta,
            request.Reason.Trim(),
            cancellationToken: cancellationToken);

        if (updatedUser is null)
        {
            throw new KeyNotFoundException($"User with ID '{request.TargetUserId}' was not found.");
        }

        var credibilityStatus = CalculateCredibilityStatus(updatedUser.CredibilityScore);

        var histories = updatedUser.CredibilityHistories
            .Select(h => new CredibilityHistoryDto(
                HistoryId: h.HistoryId,
                PointDelta: h.PointDelta,
                BalanceAfter: h.BalanceAfter,
                Reason: h.Reason ?? string.Empty,
                CreatedAt: h.CreatedAt
            ))
            .ToList();

        return new CredibilityResponseDto(
            UserId: updatedUser.AppUserId,
            FullName: updatedUser.FullName,
            Email: updatedUser.Email,
            UserType: updatedUser.UserType,
            CredibilityScore: updatedUser.CredibilityScore,
            CredibilityStatus: credibilityStatus,
            RecentHistories: histories
        );
    }

    private static string CalculateCredibilityStatus(int score)
    {
        return score switch
        {
            >= 100 => "Excellent",
            >= 80 => "Good",
            >= 50 => "Warning",
            >= 1 => "Restricted",
            _ => "Banned"
        };
    }
}

