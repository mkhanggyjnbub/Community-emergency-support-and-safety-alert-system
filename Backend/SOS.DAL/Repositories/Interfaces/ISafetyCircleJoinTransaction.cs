namespace SOS.DAL.Repositories.Interfaces;

public interface ISafetyCircleJoinTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
}
