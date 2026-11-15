namespace SOS.API.Contracts.Rescue;

public sealed class ContinueSosSupportForm
{
    public string Reason { get; init; } = string.Empty;
    public string? Description { get; init; }
    public IFormFile? Image { get; init; }
}
