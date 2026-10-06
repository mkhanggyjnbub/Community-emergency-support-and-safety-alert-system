using System.Collections.Concurrent;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.BLL.Services.Implementations;

public sealed class InMemoryLiveLocationStore : ILiveLocationStore
{
    private readonly ConcurrentDictionary<Guid, LiveLocationState> _locations = new();
    private readonly object _gate = new();

    public LiveLocationState? Get(Guid userId, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!_locations.TryGetValue(userId, out var state)) return null;
            if (state.ExpiresAt is null || state.ExpiresAt > now) return state;
            _locations.TryRemove(userId, out _);
            return null;
        }
    }

    public IReadOnlyList<LiveLocationState> GetAll(DateTimeOffset now)
    {
        lock (_gate)
        {
            foreach (var entry in _locations)
                if (entry.Value.ExpiresAt is { } expiresAt && expiresAt <= now)
                    _locations.TryRemove(entry.Key, out _);
            return _locations.Values.ToList();
        }
    }

    public void Set(LiveLocationState state)
    {
        lock (_gate) _locations[state.UserId] = state;
    }

    public bool TryUpdate(Guid userId, LiveLocationSample sample,
        DateTimeOffset now, out LiveLocationState? updated)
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
        lock (_gate) return _locations.TryRemove(userId, out _);
    }
}
