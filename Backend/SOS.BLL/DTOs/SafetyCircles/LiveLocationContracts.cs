namespace SOS.BLL.DTOs.SafetyCircles;

public sealed record LiveLocationSample(double Latitude, double Longitude, double? Accuracy, DateTimeOffset CapturedAt);

public sealed record StartLiveLocationRequest(string Duration, double Latitude, double Longitude,
    double? Accuracy, DateTimeOffset CapturedAt, double? Speed = null, LiveDeviceStatus? Device = null);

public sealed record UpdateLiveLocationRequest(double Latitude, double Longitude,
    double? Accuracy, DateTimeOffset CapturedAt, double? Speed = null, LiveDeviceStatus? Device = null);

public sealed record LiveDeviceStatus(DateTimeOffset CapturedAt, int? BatteryPercentage = null,
    bool? IsCharging = null, string? NetworkType = null, bool WifiSsidConsent = false,
    string? WifiSsid = null, string? WifiSsidStatus = null);

public sealed record UpdateLocationConsentRequest(bool Consent);

public sealed record LocationConsentResponse(Guid CircleId, bool LocationSharingConsent);

public sealed record LiveLocationResponse(Guid CircleId, Guid UserId, string DisplayName, string? AvatarUrl,
    double Latitude, double Longitude, double? Accuracy, DateTimeOffset CapturedAt,
    DateTimeOffset? ExpiresAt, DateTimeOffset FreshUntil, bool IsLive,
    double? Speed = null, LiveDeviceStatus? Device = null);

public sealed record LiveLocationStoppedResponse(Guid CircleId, Guid UserId, bool IsSharing);

public sealed record MyLiveLocationStatusResponse(bool Active, DateTimeOffset? StartedAt,
    DateTimeOffset? ExpiresAt, DateTimeOffset? LastCapturedAt);
