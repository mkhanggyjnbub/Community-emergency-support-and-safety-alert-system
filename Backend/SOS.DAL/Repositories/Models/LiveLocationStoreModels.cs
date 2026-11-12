namespace SOS.DAL.Repositories.Models;

public sealed record LiveLocationSampleData(
    double Latitude,
    double Longitude,
    double? Accuracy,
    DateTimeOffset CapturedAt,
    double? Speed = null,
    LiveDeviceStatusData? Device = null);

public sealed record LiveDeviceStatusData(DateTimeOffset CapturedAt, int? BatteryPercentage,
    bool? IsCharging, string? NetworkType, bool WifiSsidConsent, string? WifiSsid,
    string WifiSsidStatus);

public sealed record LiveLocationStateData(
    Guid UserId,
    string DisplayName,
    LiveLocationSampleData Sample,
    DateTimeOffset StartedAt,
    DateTimeOffset? ExpiresAt);
