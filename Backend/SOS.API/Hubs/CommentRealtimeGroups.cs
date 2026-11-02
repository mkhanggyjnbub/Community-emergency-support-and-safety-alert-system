namespace SOS.API.Hubs;

internal static class CommentRealtimeGroups
{
    public static string For(string targetType, Guid targetId) => targetType switch
    {
        "checkpoint" => $"comments:checkpoint:{targetId:D}",
        "dangerous_route" => $"comments:route:{targetId:D}",
        "danger_zone" => $"comments:zone:{targetId:D}",
        _ => throw new ArgumentException("Unsupported comment target type.", nameof(targetType))
    };

    public static string Normalize(string? targetType) =>
        targetType?.Trim().ToLowerInvariant().Replace('-', '_') switch
        {
            "checkpoint" => "checkpoint",
            "dangerous_route" or "route" => "dangerous_route",
            "danger_zone" or "zone" => "danger_zone",
            _ => throw new ArgumentException("Unsupported comment target type.", nameof(targetType))
        };
}
