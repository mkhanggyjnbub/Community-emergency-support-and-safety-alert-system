using SOS.BLL.Services.Interfaces;
using SOS.BLL.Mappings;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.SafetyCircles;
using SOS.BLL.Policies.Credibility;

namespace SOS.BLL.Services.Implementations;

public sealed class SafetyCircleService : ISafetyCircleService
{
    private readonly ISafetyCircleRepository _safetyCircleRepository;
    private readonly INotificationService _notificationService;
    private readonly ILiveLocationService? _liveLocations;
    private readonly ICredibilityAccessService? _credibilityAccess;

    public SafetyCircleService(
        ISafetyCircleRepository safetyCircleRepository,
        INotificationService notificationService,
        ILiveLocationService? liveLocations = null,
        ICredibilityAccessService? credibilityAccess = null)
    {
        _safetyCircleRepository = safetyCircleRepository;
        _notificationService = notificationService;
        _liveLocations = liveLocations;
        _credibilityAccess = credibilityAccess;
    }

    public async Task<SafetyCircleOverviewResponse?> GetOverviewAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(null, nameof(userId));
        }

        var circle = await _safetyCircleRepository.GetOrCreateOverviewByOwnerAsync(userId, cancellationToken);
        if (circle is null) return null;

        return circle.ToOverviewResponse();
    }

    public async Task<IReadOnlyList<SafetyCircleMembershipResponse>> GetMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));

        var memberships = await _safetyCircleRepository.GetMembershipsByUserAsync(
            userId, cancellationToken);
        return memberships
            .Where(member => member.MemberUserId == userId &&
                member.Status is "accepted" or "invited")
            .Select(member => member.ToMembershipResponse())
            .ToList();
    }

    public async Task<IReadOnlyList<SafetyCircleMemberResponse>> GetMembersAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(null, nameof(userId));
        }

        var members = await _safetyCircleRepository.GetMembersByOwnerAsync(
            userId,
            cancellationToken);

        return members.Select(member => member.ToResponse()).ToList();
    }

    public async Task<SafetyCircleMemberResponse> UpdateEvocativeNameAsync(
        Guid userId,
        Guid memberId,
        string? newName,
        CancellationToken cancellationToken = default)
    {
        await EnsureManagementAllowedAsync(userId, cancellationToken);
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(null, nameof(userId));
        }

        if (memberId == Guid.Empty)
        {
            throw new ArgumentException(null, nameof(memberId));
        }

        var trimmedName = newName?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName) || trimmedName.Length > 50)
        {
            throw new ArgumentException(null, nameof(newName));
        }

        var member = await _safetyCircleRepository.GetMemberAsync(
            userId,
            memberId,
            cancellationToken);
        if (member is null)
        {
            throw new KeyNotFoundException();
        }

        member.EvocativeName = trimmedName;
        await _safetyCircleRepository.SaveChangesAsync(cancellationToken);

        return member.ToResponse();
    }

    public async Task DeleteMemberAsync(
        Guid userId,
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        await EnsureManagementAllowedAsync(userId, cancellationToken);
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(null, nameof(userId));
        }

        if (memberId == Guid.Empty)
        {
            throw new ArgumentException(null, nameof(memberId));
        }

        var member = await _safetyCircleRepository.GetMemberAsync(
            userId,
            memberId,
            cancellationToken);
        if (member is null)
        {
            throw new KeyNotFoundException();
        }

        var removedAt = DateTime.UtcNow;
        member.Status = "removed";
        member.LocationSharingConsent = false;
        member.UpdatedAt = removedAt;
        var notification = await _notificationService.QueueSafetyCircleMemberRemovedAsync(
            userId,
            member.MemberUserId,
            member.CircleMemberId,
            member.Circle.OwnerUser.FullName,
            member.Circle.CircleName,
            removedAt,
            cancellationToken);
        await _safetyCircleRepository.SaveChangesAsync(cancellationToken);
        await _notificationService.PublishUserNotificationAsync(
            member.MemberUserId, notification, cancellationToken);
        if (_liveLocations is not null)
            await _liveLocations.RevokeMemberAsync(member.CircleId, member.MemberUserId, true, cancellationToken);
    }

    public async Task<SafetyCircleMemberPreviewResponse> PreviewMemberByCodeAsync(
        Guid ownerUserId, string? code, CancellationToken cancellationToken = default)
    {
        var target = await ResolveTargetAsync(ownerUserId, code, cancellationToken);
        return new SafetyCircleMemberPreviewResponse
        {
            ConnectionCode = target.ConnectionCode,
            FullName = target.FullName,
            AvatarUrl = target.AvatarUrl,
            UserType = target.UserType
        };
    }

    public async Task<SafetyCircleMemberResponse> AddMemberByCodeAsync(
        Guid ownerUserId, string? code, CancellationToken cancellationToken = default)
    {
        await EnsureManagementAllowedAsync(ownerUserId, cancellationToken);
        var target = await ResolveTargetAsync(ownerUserId, code, cancellationToken);
        var circle = await _safetyCircleRepository.GetOrCreateOverviewByOwnerAsync(
            ownerUserId, cancellationToken) ?? throw new KeyNotFoundException();
        await using var transaction = await _safetyCircleRepository.BeginJoinRequestAsync(
            circle.CircleId, cancellationToken) ?? throw new KeyNotFoundException();
        var member = await _safetyCircleRepository.GetMemberByCircleAndUserAsync(
            circle.CircleId, target.AppUserId, cancellationToken);
        if (member is not null && member.Status is "accepted" or "invited")
            throw new InvalidOperationException("This account is already a member or has a pending request.");
        var now = DateTime.UtcNow;
        if (member is null)
        {
            member = new SafetyCircleMember
            {
                CircleMemberId = Guid.CreateVersion7(),
                CircleId = circle.CircleId,
                MemberUserId = target.AppUserId,
                Status = "accepted",
                LocationSharingConsent = false,
                InvitedAt = now,
                JoinedAt = now,
                UpdatedAt = now
            };
            await _safetyCircleRepository.AddAsync(member, cancellationToken);
        }
        else
        {
            member.Status = "accepted";
            member.EvocativeName = null;
            member.LocationSharingConsent = false;
            member.InvitedAt = now;
            member.JoinedAt = now;
            member.UpdatedAt = now;
        }
        var notifications = await _notificationService.QueueSafetyCircleMemberJoinedAsync(
            ownerUserId,
            target.AppUserId,
            member.CircleMemberId,
            target.FullName,
            circle.CircleName,
            cancellationToken);
        await _safetyCircleRepository.SaveJoinRequestAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        member.MemberUser = target;
        foreach (var delivery in notifications)
        {
            await _notificationService.PublishUserNotificationAsync(
                delivery.RecipientUserId, delivery.Notification, cancellationToken);
        }
        return member.ToResponse();
    }

    private async Task<AppUser> ResolveTargetAsync(Guid ownerUserId, string? code,
        CancellationToken cancellationToken)
    {
        if (ownerUserId == Guid.Empty) throw new ArgumentException(null, nameof(ownerUserId));
        var normalized = code?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 100)
            throw new ArgumentException(null, nameof(code));
        var target = await _safetyCircleRepository.GetActiveUserByConnectionCodeAsync(
            normalized, cancellationToken) ?? throw new KeyNotFoundException();
        if (target.AppUserId == ownerUserId)
            throw new InvalidOperationException("You cannot add yourself to your Safety Circle.");
        return target;
    }

    public async Task<SafetyCircleJoinPreviewResponse> GetJoinPreviewAsync(
        Guid userId, string? code,
        CancellationToken cancellationToken = default)
    {
        var trimmedCode = code?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(trimmedCode) || trimmedCode.Length > 100)
            throw new ArgumentException(null, nameof(code));

        var circle = await ResolveCircleAsync(userId, trimmedCode, cancellationToken);
        var member = await _safetyCircleRepository.GetMemberByCircleAndUserAsync(
            circle.CircleId, userId, cancellationToken);
        EnsureCanRequestJoin(member);

        return circle.ToJoinPreviewResponse();
    }

    public async Task<SafetyCircleJoinRequestResponse> RequestToJoinAsync(
        Guid userId,
        string? code,
        CancellationToken cancellationToken = default)
    {
        await EnsureManagementAllowedAsync(userId, cancellationToken);
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        var trimmedCode = code?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(trimmedCode) || trimmedCode.Length > 100)
            throw new ArgumentException(null, nameof(code));

        var circle = await ResolveCircleAsync(userId, trimmedCode, cancellationToken);

        await using var transaction = await _safetyCircleRepository.BeginJoinRequestAsync(
            circle.CircleId, cancellationToken) ?? throw new KeyNotFoundException();

        var member = await _safetyCircleRepository.GetMemberByCircleAndUserAsync(
            circle.CircleId, userId, cancellationToken);
        EnsureCanRequestJoin(member);

        if (member is null)
        {
            member = new SafetyCircleMember
            {
                CircleMemberId = Guid.NewGuid(),
                CircleId = circle.CircleId,
                MemberUserId = userId,
                Status = "invited",
                LocationSharingConsent = false,
                InvitedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            await _safetyCircleRepository.AddAsync(member, cancellationToken);
        }
        else
        {
            member.Status = "invited";
            member.EvocativeName = null;
            member.LocationSharingConsent = false;
            member.InvitedAt = DateTime.UtcNow;
            member.JoinedAt = null;
            member.UpdatedAt = DateTime.UtcNow;
        }

        var notification = await _notificationService.QueueSafetyCircleRequestAsync(
            userId, circle.OwnerUserId, member.CircleMemberId, cancellationToken);
        await _safetyCircleRepository.SaveJoinRequestAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _notificationService.PublishUserNotificationAsync(
            circle.OwnerUserId, notification, cancellationToken);
        return circle.ToJoinRequestResponse(member);
    }

    public async Task ReviewJoinRequestAsync(
        Guid ownerUserId,
        Guid memberId,
        bool approve,
        CancellationToken cancellationToken = default)
    {
        await EnsureManagementAllowedAsync(ownerUserId, cancellationToken);
        if (ownerUserId == Guid.Empty) throw new ArgumentException(null, nameof(ownerUserId));
        if (memberId == Guid.Empty) throw new ArgumentException(null, nameof(memberId));

        var member = await _safetyCircleRepository.GetPendingRequestAsync(
            ownerUserId, memberId, cancellationToken);
        if (member is null) throw new KeyNotFoundException();

        var now = DateTime.UtcNow;
        member.Status = approve ? "accepted" : "declined";
        member.LocationSharingConsent = false;
        member.JoinedAt = approve ? now : null;
        member.UpdatedAt = now;
        if (approve)
        {
            var deliveries = await _notificationService.QueueSafetyCircleMemberJoinedAsync(
                ownerUserId,
                member.MemberUserId,
                member.CircleMemberId,
                member.MemberUser.FullName,
                member.Circle.CircleName,
                cancellationToken);
            await _safetyCircleRepository.SaveChangesAsync(cancellationToken);
            foreach (var delivery in deliveries)
            {
                await _notificationService.PublishUserNotificationAsync(
                    delivery.RecipientUserId, delivery.Notification, cancellationToken);
            }
            return;
        }

        var resultNotification = await _notificationService.QueueSafetyCircleRequestResultAsync(
            ownerUserId, member.MemberUserId, member.CircleMemberId, false, cancellationToken);
        await _safetyCircleRepository.SaveChangesAsync(cancellationToken);
        await _notificationService.PublishUserNotificationAsync(
            member.MemberUserId, resultNotification, cancellationToken);
    }

    private async Task<SafetyCircle> ResolveCircleAsync(Guid requesterId, string code,
        CancellationToken cancellationToken)
    {
        var target = await _safetyCircleRepository.GetActiveUserByConnectionCodeAsync(code, cancellationToken)
            ?? throw new KeyNotFoundException();
        if (target.AppUserId == requesterId)
            throw new InvalidOperationException("You cannot join your own Safety Circle.");
        return await _safetyCircleRepository.GetOrCreateOverviewByOwnerAsync(target.AppUserId, cancellationToken)
            ?? throw new KeyNotFoundException();
    }

    private static void EnsureCanRequestJoin(SafetyCircleMember? member)
    {
        if (member?.Status == "accepted")
            throw new InvalidOperationException("You have already joined this Safety Circle.");
        if (member?.Status == "invited")
            throw new InvalidOperationException("You already have a pending request to join this Safety Circle.");
    }

    private Task EnsureManagementAllowedAsync(Guid userId, CancellationToken cancellationToken) =>
        _credibilityAccess?.EnsureAllowedAsync(
            userId,
            CredibilityFeatureCodes.SafetyCircleManage,
            cancellationToken) ?? Task.CompletedTask;

}
