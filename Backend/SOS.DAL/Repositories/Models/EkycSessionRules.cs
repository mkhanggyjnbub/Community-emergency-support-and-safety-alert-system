using System.Text.Json;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Ekyc;
namespace SOS.DAL.Repositories.Models;
public static class EkycSessionRules
{
    public static bool CanComplete(EkycVerification? latest, Guid id, DateTime now) => latest != null
        && latest.VerificationId == id && latest.ProcessingState == "processing" && latest.LeaseExpiresAt > now;
    public static bool CanVerify(EkycVerification row)
    {
        if (row.ProviderMode != "VNPT" || row.ProcessingState != "completed"
            || row.CheckOutcome != "Passed" || row.SafeErrorCode != null) return false;
        try { return EkycVerdicts.AllPassed(JsonSerializer.Deserialize<EkycStepResult[]>(row.StepResults) ?? []); }
        catch (JsonException) { return false; }
    }
}
