namespace SOS.API.Contracts.Map;

public sealed class CreateCheckpointForm
{
    public Guid ClientRequestId { get; init; }
    public string CheckpointName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double CurrentLatitude { get; init; }
    public double CurrentLongitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public string Visibility { get; init; } = "public";
    public DateTime? ExpiresAt { get; init; }
    public IFormFile? Image { get; init; }
}

public sealed class CreateManagedCheckpointForm
{
    public string CheckpointName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public string Status { get; init; } = "pending";
    public string Visibility { get; init; } = "public";
    public DateTime? ExpiresAt { get; init; }
    public IFormFile? Image { get; init; }
}

public sealed class UpdateCheckpointForm
{
    public string CheckpointName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public string Status { get; init; } = "pending";
    public string Visibility { get; init; } = "public";
    public DateTime? ExpiresAt { get; init; }
    public IFormFile? Image { get; init; }
}

public sealed class CreateDangerousRouteForm
{
    public string RouteName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double StartLatitude { get; init; }
    public double StartLongitude { get; init; }
    public double EndLatitude { get; init; }
    public double EndLongitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public DateTime? ExpiresAt { get; init; }
    public string Visibility { get; init; } = "public";
    public string? PathCoordinates { get; init; }
    public IFormFile? Image { get; init; }
}

public class CreateManagedDangerousRouteForm
{
    public string RouteName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double StartLatitude { get; init; }
    public double StartLongitude { get; init; }
    public double EndLatitude { get; init; }
    public double EndLongitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public string Status { get; init; } = "pending";
    public DateTime? ExpiresAt { get; init; }
    public string Visibility { get; init; } = "public";
    public string? PathCoordinates { get; init; }
    public IFormFile? Image { get; init; }
}

public sealed class UpdateManagedDangerousRouteForm : CreateManagedDangerousRouteForm
{
}

public class CreateDangerZoneForm
{
    public string ZoneName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? Boundary { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public string Status { get; init; } = "pending";
    public DateTime? ExpiresAt { get; init; }
    public IFormFile? Image { get; init; }
}

public sealed class UpdateDangerZoneForm : CreateDangerZoneForm
{
}
