namespace SOS.DAL.Entities;

public sealed class SosCompletionConfirmation
{
    public Guid ConfirmationId { get; set; }
    public Guid SosRequestId { get; set; }
    public Guid InitiatedByRescueRequestId { get; set; }
    public int AttemptNumber { get; set; }
    public string Status { get; set; } = null!;
    public DateTime StartedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public string? ContinueReason { get; set; }
    public string? ContinueDescription { get; set; }
    public string? ContinueEvidenceUrl { get; set; }

    public SosRequest SosRequest { get; set; } = null!;
    public RescueRequest InitiatedByRescueRequest { get; set; } = null!;
}
