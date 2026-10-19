namespace SOS.DAL.Repositories.Models;

public sealed record LiveLocationSampleData(
    double Latitude,
    double Longitude,
    double? Accuracy,
    DateTimeOffset CapturedAt);

public sealed record LiveLocationStateData(
    Guid UserId,
    string DisplayName,
    LiveLocationSampleData Sample,
    DateTimeOffset StartedAt,
    DateTimeOffset? ExpiresAt);
