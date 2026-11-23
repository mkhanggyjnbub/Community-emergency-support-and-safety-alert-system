using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SOS.DAL.Repositories.Models;

public static class SupporterLifecycleJson
{
    public const string Empty = "{\"version\":1,\"events\":[],\"summary\":{}}";

    private static readonly string[] DemotionTypes =
        ["automatic_demotion", "manual_demotion", "hard_demotion"];

    public static string Append(string? json, SupporterLifecycleEvent lifecycleEvent, DateTime now)
    {
        var root = Parse(json);
        var events = (JsonArray)root["events"]!;
        if (events.OfType<JsonObject>().Any(item =>
                string.Equals(item["idempotencyKey"]?.GetValue<string>(), lifecycleEvent.IdempotencyKey,
                    StringComparison.Ordinal)))
            return root.ToJsonString();

        events.Add(JsonSerializer.SerializeToNode(lifecycleEvent, SerializerOptions));
        root["summary"] = BuildSummary(events, now);
        return root.ToJsonString();
    }

    public static SupporterDemotionSnapshot? LatestUnreinstatedDemotion(string? json)
    {
        var events = (JsonArray)Parse(json)["events"]!;
        var lastReinstatement = events.OfType<JsonObject>()
            .Where(item => EventType(item) is "reinstated" or "demotion_reversed")
            .Select(EffectiveAt)
            .Where(item => item.HasValue)
            .Max();
        return events.OfType<JsonObject>()
            .Where(item => DemotionTypes.Contains(EventType(item), StringComparer.Ordinal))
            .Select(item => new SupporterDemotionSnapshot(
                Guid.TryParse(item["eventId"]?.GetValue<string>(), out var id) ? id : Guid.Empty,
                EventType(item) ?? string.Empty,
                EffectiveAt(item) ?? DateTime.MinValue,
                Guid.TryParse(item["supportPointHistoryId"]?.GetValue<string>(), out var historyId)
                    ? historyId : null,
                Guid.TryParse(item["violationRecordId"]?.GetValue<string>(), out var violationId)
                    ? violationId : null,
                item["reasonCode"]?.GetValue<string>(),
                item["reason"]?.GetValue<string>()))
            .Where(item => item.EventId != Guid.Empty && item.EffectiveAt > (lastReinstatement ?? DateTime.MinValue))
            .OrderByDescending(item => item.EffectiveAt)
            .FirstOrDefault();
    }

    public static int DemotionCount(string? json, DateTime? since = null)
    {
        var events = (JsonArray)Parse(json)["events"]!;
        return EffectiveDemotions(events).Count(item =>
            !since.HasValue || EffectiveAt(item) >= since);
    }

    public static bool ContainsEvent(string? json, Guid eventId) =>
        ((JsonArray)Parse(json)["events"]!).OfType<JsonObject>().Any(item =>
            Guid.TryParse(item["eventId"]?.GetValue<string>(), out var id) && id == eventId);

    public static bool HasOpenReinstatementProbation(string? json)
    {
        var events = ((JsonArray)Parse(json)["events"]!).OfType<JsonObject>()
            .Select(item => new { Type = EventType(item), At = EffectiveAt(item) })
            .Where(item => item.At.HasValue)
            .ToArray();
        var reinstatedAt = events.Where(item => item.Type == "reinstated").Max(item => item.At);
        if (!reinstatedAt.HasValue) return false;
        var completedAt = events.Where(item => item.Type == "probation_completed").Max(item => item.At);
        return !completedAt.HasValue || completedAt < reinstatedAt;
    }

    public static IReadOnlyList<SupporterLifecycleEvent> ReadEvents(string? json)
    {
        var events = (JsonArray)Parse(json)["events"]!;
        return events
            .Select(item => item?.Deserialize<SupporterLifecycleEvent>(SerializerOptions))
            .Where(item => item is not null)
            .Cast<SupporterLifecycleEvent>()
            .OrderByDescending(item => item.EffectiveAt)
            .ToArray();
    }

    private static JsonObject Parse(string? json)
    {
        JsonObject root;
        try
        {
            root = string.IsNullOrWhiteSpace(json)
                ? JsonNode.Parse(Empty)!.AsObject()
                : JsonNode.Parse(json)!.AsObject();
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("Supporter lifecycle JSON is invalid.", exception);
        }
        root["version"] ??= 1;
        if (root["events"] is not JsonArray) root["events"] = new JsonArray();
        if (root["summary"] is not JsonObject) root["summary"] = new JsonObject();
        return root;
    }

    private static JsonObject BuildSummary(JsonArray events, DateTime now)
    {
        var demotions = EffectiveDemotions(events)
            .Select(EffectiveAt).Where(item => item.HasValue).Select(item => item!.Value)
            .OrderBy(item => item).ToArray();
        var reinstatements = events.OfType<JsonObject>()
            .Where(item => EventType(item) is "reinstated" or "demotion_reversed")
            .Select(EffectiveAt).Where(item => item.HasValue).Select(item => item!.Value)
            .OrderBy(item => item).ToArray();
        var recentCount = demotions.Count(item => item >= now.AddMonths(-12));
        var cooldownDays = recentCount >= 3 ? 90 : demotions.Length >= 2 ? 60 : demotions.Length == 1 ? 30 : 0;
        var summary = new JsonObject
        {
            ["demotionCount"] = demotions.Length,
            ["demotionsInLast12Months"] = recentCount,
            ["lastDemotedAt"] = demotions.LastOrDefault() == default
                ? null : demotions.Last().ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            ["lastReinstatedAt"] = reinstatements.LastOrDefault() == default
                ? null : reinstatements.Last().ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)
        };
        summary["cooldownUntil"] = demotions.Length == 0 ? null
            : demotions.Last().AddDays(cooldownDays).ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        return summary;
    }

    private static IReadOnlyList<JsonObject> EffectiveDemotions(JsonArray events)
    {
        var effective = new List<JsonObject>();
        foreach (var item in events.OfType<JsonObject>()
                     .OrderBy(entry => EffectiveAt(entry) ?? DateTime.MinValue))
        {
            if (DemotionTypes.Contains(EventType(item), StringComparer.Ordinal))
            {
                effective.Add(item);
            }
            else if (EventType(item) == "demotion_reversed" && effective.Count > 0)
            {
                effective.RemoveAt(effective.Count - 1);
            }
        }
        return effective;
    }

    private static string? EventType(JsonObject item) => item["eventType"]?.GetValue<string>();

    private static DateTime? EffectiveAt(JsonObject item) =>
        DateTime.TryParse(item["effectiveAt"]?.GetValue<string>(), CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value)
            ? value : null;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
}

public sealed record SupporterLifecycleEvent(
    Guid EventId,
    string EventType,
    string FromUserType,
    string? FromSupporterStatus,
    string ToUserType,
    string? ToSupporterStatus,
    int SupportPointsAtEvent,
    int CredibilityScoreAtEvent,
    Guid? SupportPointHistoryId,
    Guid? ViolationRecordId,
    Guid? RegistrationId,
    string ReasonCode,
    string Reason,
    Guid? PerformedByStaffId,
    DateTime EffectiveAt,
    string IdempotencyKey);

public sealed record SupporterDemotionSnapshot(
    Guid EventId,
    string EventType,
    DateTime EffectiveAt,
    Guid? SupportPointHistoryId,
    Guid? ViolationRecordId,
    string? ReasonCode,
    string? Reason);
