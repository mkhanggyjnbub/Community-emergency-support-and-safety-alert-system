namespace SOS.BLL.Services.Interfaces;

public interface IRescueArrivalService
{
    Task EvaluateAsync(
        Guid supporterUserId,
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default);
}
