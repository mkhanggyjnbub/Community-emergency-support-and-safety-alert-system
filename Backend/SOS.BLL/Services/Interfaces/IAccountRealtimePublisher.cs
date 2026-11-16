namespace SOS.BLL.Services.Interfaces;

public interface IAccountRealtimePublisher
{
    Task PublishRegistrationChangedAsync(Guid userId) => Task.CompletedTask;
    Task PublishChangedAsync(string accountType);
}
