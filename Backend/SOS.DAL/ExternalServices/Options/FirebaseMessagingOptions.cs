namespace SOS.DAL.ExternalServices.Options;

public sealed class FirebaseMessagingOptions
{
    public const string SectionName = "FirebaseMessaging";
    public string? ProjectId { get; init; }
    public string? ServiceAccountPath { get; init; }
}
