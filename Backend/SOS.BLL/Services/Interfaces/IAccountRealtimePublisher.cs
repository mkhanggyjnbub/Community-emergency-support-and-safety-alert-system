namespace SOS.BLL.Services.Interfaces;

public interface IAccountRealtimePublisher
{
    Task PublishChangedAsync(string accountType);
}
