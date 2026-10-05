using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.BLL.Services.Interfaces;

public sealed record LiveLocationState(Guid UserId, string DisplayName,
    LiveLocationSample Sample, DateTimeOffset StartedAt, DateTimeOffset? ExpiresAt);

public interface ILiveLocationStore
{
    LiveLocationState? Get(Guid userId, DateTimeOffset now);
    IReadOnlyList<LiveLocationState> GetAll(DateTimeOffset now);
    void Set(LiveLocationState state);
    bool TryUpdate(Guid userId, LiveLocationSample sample, DateTimeOffset now,
        out LiveLocationState? updated);
    bool Remove(Guid userId);
}
