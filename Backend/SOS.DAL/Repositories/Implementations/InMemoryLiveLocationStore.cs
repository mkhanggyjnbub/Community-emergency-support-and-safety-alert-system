using System.Collections.Concurrent;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class InMemoryLiveLocationStore : ILiveLocationStore
{
    private readonly ConcurrentDictionary<Guid, LiveLocationStateData> _locations = new();
    private readonly object _gate = new();

    public LiveLocationStateData? Get(Guid userId, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!_locations.TryGetValue(userId, out var state)) return null;
            if (state.ExpiresAt is null || state.ExpiresAt > now) return state;
            _locations.TryRemove(userId, out _);
            return null;
        }
    }

    public IReadOnlyList<LiveLocationStateData> GetAll(DateTimeOffset now)
    {
        lock (_gate)
        {
            foreach (var entry in _locations)
            {
                if (entry.Value.ExpiresAt is { } expiresAt && expiresAt <= now)
                {
                    _locations.TryRemove(entry.Key, out _);
                }
            }

            return _locations.Values.ToList();
        }
    }

    public void Set(LiveLocationStateData state)
    {
        lock (_gate)
        {
            _locations[state.UserId] = state;
        }
    }

    public bool TryUpdate(
        Guid userId,
        LiveLocationSampleData sample,
        DateTimeOffset now,
        out LiveLocationStateData? updated)
    {
        lock (_gate)
        {
            var state = Get(userId, now);
            if (state is null || sample.CapturedAt < state.Sample.CapturedAt)
            {
                updated = null;
                return false;
            }

            updated = state with { Sample = sample };
            _locations[userId] = updated;
            return true;
        }
    }

    public bool Remove(Guid userId)
    {
        lock (_gate)
        {
            return _locations.TryRemove(userId, out _);
        }
    }
}
