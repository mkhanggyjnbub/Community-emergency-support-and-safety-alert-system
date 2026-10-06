using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.BLL.Services.Interfaces;

public interface ISafetyCircleService
{
    Task<SafetyCircleOverviewResponse?> GetOverviewAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SafetyCircleMembershipResponse>> GetMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SafetyCircleMemberResponse>> GetMembersAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<SafetyCircleMemberResponse> UpdateEvocativeNameAsync(
        Guid userId,
        Guid memberId,
        string? newName,
        CancellationToken cancellationToken = default);

    Task DeleteMemberAsync(
        Guid userId,
        Guid memberId,
        CancellationToken cancellationToken = default);

    Task<SafetyCircleMemberPreviewResponse> PreviewMemberByCodeAsync(
        Guid ownerUserId, string? code, CancellationToken cancellationToken = default);

    Task<SafetyCircleMemberResponse> AddMemberByCodeAsync(
        Guid ownerUserId, string? code, CancellationToken cancellationToken = default);

    Task<SafetyCircleJoinRequestResponse> RequestToJoinAsync(
        Guid userId,
        string? code,
        CancellationToken cancellationToken = default);

    Task<SafetyCircleJoinPreviewResponse> GetJoinPreviewAsync(
        Guid userId, string? code,
        CancellationToken cancellationToken = default);

    Task ReviewJoinRequestAsync(
        Guid ownerUserId,
        Guid memberId,
        bool approve,
        CancellationToken cancellationToken = default);

}
