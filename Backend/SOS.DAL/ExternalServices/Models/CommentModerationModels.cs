using System.Text.Json.Serialization;

namespace SOS.DAL.ExternalServices.Models;

public sealed record CommentModerationRequest(string Content, string TargetType, string? Name, string? Description);

public sealed record CommentModerationDecision(
    [property: JsonPropertyName("violation_flags")] string[] ViolationFlags,
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("confidence")] decimal Confidence,
    [property: JsonPropertyName("reason")] string Reason);

public sealed record CommentModerationAnalysis(
    CommentModerationDecision Decision, string ModelVersion, DateTime ModeratedAt);
