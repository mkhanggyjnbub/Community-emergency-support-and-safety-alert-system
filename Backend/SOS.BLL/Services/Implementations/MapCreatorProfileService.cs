using SOS.BLL.DTOs.Profile;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class MapCreatorProfileService(
    ICheckpointRepository checkpoints, IDangerousRouteRepository routes, IDangerZoneRepository zones,
    ICommentRepository comments, IUserRepository users, IStaffRepository staff,
    IGenericRepository<EkycVerification> verifications) : IMapCreatorProfileService
{
    public async Task<SosUserProfileResponse> GetAsync(string targetType, Guid targetId, Guid actorId,
        string loginType, string role, CancellationToken cancellationToken)
    {
        var missing = new KeyNotFoundException("Creator profile is unavailable.");
        var isUser = loginType == AuthConstants.UserLoginType;
        var isMapModerator = loginType == AuthConstants.StaffLoginType && role == "MapModerator";
        if (actorId == Guid.Empty || (!isUser && loginType != AuthConstants.StaffLoginType))
            throw missing;

        Guid? ownerId = isUser ? actorId : null;
        var (userId, staffId) = targetType == "comment"
            ? await FindCommentAuthorAsync(targetId, ownerId, isMapModerator, cancellationToken)
            : await FindMapCreatorAsync(targetType, targetId, ownerId, isMapModerator, cancellationToken);

        if (userId is Guid appUserId)
        {
            var user = await users.FirstOrDefaultAsync(item => item.AppUserId == appUserId, cancellationToken) ?? throw missing;
            var verified = await verifications.ExistsAsync(
                item => item.AppUserId == appUserId && item.Status == "approved", cancellationToken);
            return SosProfileService.ToMiniProfile(user, verified);
        }

        if (staffId is Guid staffUserId)
        {
            var creator = await staff.FirstOrDefaultAsync(item => item.StaffId == staffUserId, cancellationToken) ?? throw missing;
            return new(creator.StaffId, creator.FullName, creator.AvatarUrl, creator.Position, null,
                null, SosProfileService.ProfileStatus(creator.Status));
        }

        throw missing;
    }

    private async Task<(Guid? User, Guid? Staff)> FindCommentAuthorAsync(Guid commentId, Guid? ownerId,
        bool isMapModerator, CancellationToken ct)
    {
        var comment = await comments.FindPublishedAsync(commentId, ct);
        if (comment is null) return default;
        var (parentType, parentId) = comment.CheckpointId is Guid checkpointId ? ("checkpoint", checkpointId)
            : comment.RouteId is Guid routeId ? ("dangerous_route", routeId)
            : comment.ZoneId is Guid zoneId ? ("danger_zone", zoneId) : ("", Guid.Empty);
        if (!(await FindMapTargetAsync(parentType, parentId, ownerId, isMapModerator, ct)).Visible)
            return default;
        return (comment.AuthorUserId, null);
    }

    private async Task<(Guid? User, Guid? Staff)> FindMapCreatorAsync(string type, Guid id, Guid? ownerId,
        bool isMapModerator, CancellationToken ct)
    {
        var target = await FindMapTargetAsync(type, id, ownerId, isMapModerator, ct);
        return target.Visible ? (target.User, target.Staff) : default;
    }

    private async Task<(bool Visible, Guid? User, Guid? Staff)> FindMapTargetAsync(string type, Guid id,
        Guid? ownerId, bool isMapModerator, CancellationToken ct)
    {
        switch (type)
        {
            case "checkpoint":
                var checkpoint = await checkpoints.GetDetailAsync(id, isMapModerator, ct);
                if (checkpoint is null && ownerId.HasValue)
                {
                    var owned = await checkpoints.GetDetailAsync(id, true, ct);
                    if (owned?.CreatedByAppUserId == ownerId) checkpoint = owned;
                }
                return (checkpoint is not null, checkpoint?.CreatedByAppUserId, checkpoint?.CreatedByStaffId);
            case "dangerous_route":
                var route = await routes.GetDetailAsync(id, isMapModerator, ct);
                if (route is null && ownerId.HasValue)
                {
                    var owned = await routes.GetDetailAsync(id, true, ct);
                    if (owned?.CreatedByAppUserId == ownerId) route = owned;
                }
                return (route is not null, route?.CreatedByAppUserId, route?.CreatedByStaffId);
            case "danger_zone":
                var zone = await zones.GetDetailAsync(id, isMapModerator, ct);
                return (zone is not null, null, zone?.CreatedByStaffId);
            default:
                return default;
        }
    }
}
