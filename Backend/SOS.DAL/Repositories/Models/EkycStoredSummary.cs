using System.Text.Json;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Ekyc;
namespace SOS.DAL.Repositories.Models;
// Versioned, sanitized application metadata in the existing TEXT field, never a document/image URL.
public sealed record EkycStoredSummary(string Provider, string Processing, string Decision, string Outcome,
    EkycStepResult[] Steps, Guid? RequestId, string? ConsentVersion, DateTime? ConsentAt,
    DateTime? CompletedAt, DateTime? LeaseExpiresAt, string? ErrorCode)
{
    private const string Prefix = "sos-ekyc-summary/v1:";
    public static void Save(EkycVerification row) => row.DocumentReference = Prefix + JsonSerializer.Serialize(new EkycStoredSummary(
        row.ProviderMode, row.ProcessingState, row.DecisionState, row.CheckOutcome,
        JsonSerializer.Deserialize<EkycStepResult[]>(row.StepResults) ?? [], row.ClientRequestId,
        row.ConsentVersion, row.ConsentAt, row.CompletedAt, row.LeaseExpiresAt, row.SafeErrorCode));
    public static void Load(EkycVerification row)
    {
        if (row.DocumentReference?.StartsWith(Prefix, StringComparison.Ordinal) != true) {
            row.ProviderMode = "Legacy"; row.ProcessingState = "legacy"; row.DecisionState = row.Status;
            row.CheckOutcome = "Inconclusive"; return;
        }
        try {
            var value = JsonSerializer.Deserialize<EkycStoredSummary>(row.DocumentReference[Prefix.Length..]);
            if (value == null || value.Provider is not ("VNPT" or "Mock")) throw new JsonException();
            row.ProviderMode = value.Provider; row.ProcessingState = value.Processing; row.DecisionState = value.Decision;
            row.CheckOutcome = value.Outcome; row.StepResults = JsonSerializer.Serialize(value.Steps ?? []);
            row.ClientRequestId = value.RequestId; row.ConsentVersion = value.ConsentVersion; row.ConsentAt = value.ConsentAt;
            row.CompletedAt = value.CompletedAt; row.LeaseExpiresAt = value.LeaseExpiresAt; row.SafeErrorCode = value.ErrorCode;
        } catch (JsonException) {
            row.ProviderMode = "Unknown"; row.ProcessingState = "error"; row.DecisionState = "inconclusive";
            row.CheckOutcome = "Inconclusive"; row.StepResults = "[]"; row.SafeErrorCode = "STORED_RESULT_UNKNOWN";
        }
    }
}
