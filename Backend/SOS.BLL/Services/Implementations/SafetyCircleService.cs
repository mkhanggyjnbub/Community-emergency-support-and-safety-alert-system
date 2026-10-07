using SOS.BLL.Services.Interfaces;
using SOS.BLL.Mappings;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.SafetyCircles;

namespace SOS.BLL.Services.Implementations;

public sealed class SafetyCircleService : ISafetyCircleService
{
    private readonly ISafetyCircleRepository _safetyCircleRepository;
    private readonly IQrCodeGenerator _qrCodeGenerator;
    private readonly INotificationService _notificationService;

    public SafetyCircleService(
        ISafetyCircleRepository safetyCircleRepository,
        IQrCodeGenerator qrCodeGenerator,
        INotificationService notificationService)
    {
        _safetyCircleRepository = safetyCircleRepository;
        _qrCodeGenerator = qrCodeGenerator;
        _notificationService = notificationService;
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
    }

    public async Task<SafetyCircleJoinPreviewResponse> GetJoinPreviewAsync(
        string? code,
        CancellationToken cancellationToken = default)
    {
        var trimmedCode = code?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedCode) || trimmedCode.Length > 100)
            throw new ArgumentException(null, nameof(code));

        var circle = await _safetyCircleRepository.GetCircleByConnectionCodeAsync(trimmedCode, cancellationToken);
        if (circle is null) throw new KeyNotFoundException();

        return circle.ToJoinPreviewResponse();
    }

    public async Task<SafetyCircleJoinRequestResponse> RequestToJoinAsync(
        Guid userId,
        string? code,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        var trimmedCode = code?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedCode) || trimmedCode.Length > 100)
            throw new ArgumentException(null, nameof(code));

        var circle = await _safetyCircleRepository.GetCircleByConnectionCodeAsync(trimmedCode, cancellationToken);
        if (circle is null) throw new KeyNotFoundException();
        if (circle.OwnerUserId == userId)
            throw new InvalidOperationException("You are already the owner of this Safety Circle.");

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
        return circle.ToJoinRequestResponse(member);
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

    public async Task<SafetyCircleQrResponse> GetInviteQrAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));

        var circle = await _safetyCircleRepository.GetOverviewByOwnerAsync(
            userId,
            cancellationToken) ?? throw new KeyNotFoundException();
        return new SafetyCircleQrResponse
        {
            Svg = _qrCodeGenerator.GenerateSvg(circle.OwnerUser.ConnectionCode)
        };
    }

}
