using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Interfaces;
public interface IActivityContextAccessor { ActivityContext Current { get; } }
public sealed class BackgroundActivityContextAccessor : IActivityContextAccessor
{
    public ActivityContext Current => new();
}
