using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.BLL.Services.Implementations;

public sealed class SafetyCircleService : ISafetyCircleService
{
    private readonly ISafetyCircleRepository _safetyCircleRepository;
    private readonly INotificationService _notificationService;
    private readonly ILiveLocationService? _liveLocations;

    public SafetyCircleService(
        ISafetyCircleRepository safetyCircleRepository,
        INotificationService notificationService,
        ILiveLocationService? liveLocations = null)
    {
        _safetyCircleRepository = safetyCircleRepository;
        _notificationService = notificationService;
        _liveLocations = liveLocations;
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

        return new SafetyCircleOverviewResponse
        {
            CircleId = circle.CircleId,
            CircleName = circle.CircleName,
            Owner = new SafetyCircleOwnerResponse
            {
                UserId = circle.OwnerUserId,
                ConnectionCode = circle.OwnerUser.ConnectionCode,
                FullName = circle.OwnerUser.FullName,
                UserType = circle.OwnerUser.UserType,
                AvatarUrl = circle.OwnerUser.AvatarUrl
            },
            Members = circle.SafetyCircleMembers
                .OrderBy(member => member.JoinedAt ?? member.InvitedAt)
                .ThenBy(member => member.CircleMemberId)
                .Select(member => new SafetyCircleOverviewMemberResponse
                {
                    CircleMemberId = member.CircleMemberId,
                    UserId = member.MemberUserId,
                    ConnectionCode = member.MemberUser.ConnectionCode,
                    FullName = member.MemberUser.FullName,
                    EvocativeName = member.EvocativeName,
                    UserType = member.MemberUser.UserType,
                    Status = member.Status,
                    LocationSharingConsent = member.LocationSharingConsent,
                    AvatarUrl = member.MemberUser.AvatarUrl
                })
                .ToList()
        };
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
            .Select(member => new SafetyCircleMembershipResponse
            {
                CircleId = member.CircleId,
                CircleName = member.Circle.CircleName,
                OwnerName = member.Circle.OwnerUser.FullName,
                OwnerAvatarUrl = member.Circle.OwnerUser.AvatarUrl,
                Status = member.Status,
                JoinedAt = member.JoinedAt,
                LocationSharingConsent = member.LocationSharingConsent,
                Members = member.Status == "accepted"
                    ? member.Circle.SafetyCircleMembers
                        .Where(other => other.Status == "accepted")
                        .OrderBy(other => other.JoinedAt)
                        .Select(other => new SafetyCircleParticipantResponse
                        {
                            UserId = other.MemberUserId,
                            FullName = other.MemberUser.FullName,
                            AvatarUrl = other.MemberUser.AvatarUrl
                        })
                        .ToList()
                    : []
            })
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

        return members.Select(ToResponse).ToList();
    }

    public async Task<SafetyCircleMemberResponse> UpdateEvocativeNameAsync(
        Guid userId,
        Guid memberId,
        string? newName,
        CancellationToken cancellationToken = default)
    {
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

        return ToResponse(member);
    }

    public async Task DeleteMemberAsync(
        Guid userId,
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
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

        member.Status = "removed";
        member.LocationSharingConsent = false;
        await _safetyCircleRepository.SaveChangesAsync(cancellationToken);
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
        await _safetyCircleRepository.SaveJoinRequestAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        member.MemberUser = target;
        return ToResponse(member);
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

        return new SafetyCircleJoinPreviewResponse
        {
            ConnectionCode = circle.OwnerUser.ConnectionCode,
            CircleName = circle.CircleName,
            OwnerName = circle.OwnerUser.FullName
        };
    }

    public async Task<SafetyCircleJoinRequestResponse> RequestToJoinAsync(
        Guid userId,
        string? code,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        var trimmedCode = code?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(trimmedCode) || trimmedCode.Length > 100)
            throw new ArgumentException(null, nameof(code));

        var circle = await ResolveCircleAsync(userId, trimmedCode, cancellationToken);

        await using var transaction = await _safetyCircleRepository.BeginJoinRequestAsync(
            circle.CircleId, cancellationToken) ?? throw new KeyNotFoundException();

        var member = await _safetyCircleRepository.GetMemberByCircleAndUserAsync(
            circle.CircleId, userId, cancellationToken);
        if (member is not null && (member.Status == "accepted" || member.Status == "invited"))
            throw new InvalidOperationException("You already belong to this circle or have a pending request.");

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
        await _notificationService.PublishSafetyCircleRequestAsync(
            circle.OwnerUserId, notification, cancellationToken);
        return new SafetyCircleJoinRequestResponse
        {
            CircleMemberId = member.CircleMemberId,
            CircleName = circle.CircleName,
            OwnerName = circle.OwnerUser.FullName,
            Status = member.Status
        };
    }

    public async Task ReviewJoinRequestAsync(
        Guid ownerUserId,
        Guid memberId,
        bool approve,
        CancellationToken cancellationToken = default)
    {
        if (ownerUserId == Guid.Empty) throw new ArgumentException(null, nameof(ownerUserId));
        if (memberId == Guid.Empty) throw new ArgumentException(null, nameof(memberId));

        var member = await _safetyCircleRepository.GetPendingRequestAsync(
            ownerUserId, memberId, cancellationToken);
        if (member is null) throw new KeyNotFoundException();

        member.Status = approve ? "accepted" : "declined";
        member.LocationSharingConsent = false;
        member.JoinedAt = approve ? DateTime.UtcNow : null;
        await _safetyCircleRepository.SaveChangesAsync(cancellationToken);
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

    private static SafetyCircleMemberResponse ToResponse(SafetyCircleMember member)
    {
        return new SafetyCircleMemberResponse
        {
            CircleMemberId = member.CircleMemberId,
            MemberUserId = member.MemberUserId,
            FullName = member.MemberUser.FullName,
            AvatarUrl = member.MemberUser.AvatarUrl,
            EvocativeName = member.EvocativeName,
            Status = member.Status
        };
    }
}
