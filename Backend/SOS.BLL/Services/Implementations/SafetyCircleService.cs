using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.BLL.Services.Implementations;

public sealed class SafetyCircleService : ISafetyCircleService
{
    private readonly ISafetyCircleRepository _safetyCircleRepository;

    public SafetyCircleService(ISafetyCircleRepository safetyCircleRepository)
    {
        _safetyCircleRepository = safetyCircleRepository;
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
