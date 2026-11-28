namespace SOS.API.Contracts.Reports;
public sealed class CreateReportForm
{
    public string TargetType { get; set; } = "";
    public Guid TargetId { get; set; }
    public Guid? BehaviorId { get; set; }
    public string Reason { get; set; } = "";
    public Guid? ClientRequestId { get; set; }
    public IFormFile? Image { get; set; }
}
