using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
namespace SOS.DAL.Entities;
public partial class EkycVerification
{
    [JsonIgnore]
    public byte[]? DocumentFingerprint { get; set; }

    [NotMapped]
    public string ProviderMode { get; set; } = "Legacy";
    [NotMapped]
    public string ProcessingState { get; set; } = "legacy";
    [NotMapped]
    public string DecisionState { get; set; } = "legacy";
    [NotMapped]
    public string CheckOutcome { get; set; } = "Inconclusive";
    [NotMapped]
    public string StepResults { get; set; } = "[]";
    [NotMapped]
    public Guid? ClientRequestId { get; set; }
    [NotMapped]
    public string? ConsentVersion { get; set; }
    [NotMapped]
    public DateTime? ConsentAt { get; set; }
    [NotMapped]
    public DateTime? CompletedAt { get; set; }
    [NotMapped]
    public DateTime? LeaseExpiresAt { get; set; }
    [NotMapped]
    public string? SafeErrorCode { get; set; }
}
