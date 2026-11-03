namespace SOS.BLL.DTOs.Profile;

public sealed record UpdateSupportLocationRequest(
    double Latitude,
    double Longitude,
    decimal? AccuracyM,
    DateTimeOffset CapturedAt);
