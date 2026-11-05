using System.Text.Json;
namespace SOS.DAL.ExternalServices.Ekyc;
public static class EkycVerdicts
{
    public static readonly string[] StepNames = ["card-front-liveness", "card-back-liveness", "ocr", "face-liveness", "face-compare"];
    public static JsonElement Object(JsonElement root) {
        if (root.ValueKind == JsonValueKind.Object) foreach (var name in new[] { "object", "data" })
            if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object) return value;
        return root;
    }
    public static string? Text(JsonElement root, string name) => root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    public static string Map(string step, JsonElement response)
    {
        var value = Object(response);
        if (step == "ocr") return new[] { "id", "name", "birth_day" }.Any(k => !string.IsNullOrWhiteSpace(Text(value, k))) ? "Extracted" : "Inconclusive";
        if (step == "face-compare") return Text(value, "msg")?.Trim().ToUpperInvariant() switch {
            "MATCH" => "Passed", "NOT_MATCH" or "NOT MATCH" or "UNMATCH" or "UNMATCHED" or "NO_MATCH" => "Failed", _ => "Inconclusive" };
        return Text(value, "liveness")?.Trim().ToLowerInvariant() switch {
            "success" or "pass" or "passed" or "live" => "Passed", "fail" or "failed" or "fake" or "spoof" => "Failed", _ => "Inconclusive" };
    }
    public static bool AllPassed(IReadOnlyList<EkycStepResult> steps) => steps.Count == StepNames.Length
        && StepNames.All(name => steps.Count(s => s.Name == name && s.Status == (name == "ocr" ? "Extracted" : "Passed") && s.ErrorCode == null) == 1);
}
