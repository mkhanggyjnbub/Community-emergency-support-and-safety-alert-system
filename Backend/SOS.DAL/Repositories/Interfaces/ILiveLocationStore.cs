using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface ILiveLocationStore
{
    LiveLocationStateData? Get(Guid userId, DateTimeOffset now);

    IReadOnlyList<LiveLocationStateData> GetAll(DateTimeOffset now);

    void Set(LiveLocationStateData state);

    bool TryUpdate(
        Guid userId,
        LiveLocationSampleData sample,
        DateTimeOffset now,
        out LiveLocationStateData? updated);

    bool Remove(Guid userId);
}
