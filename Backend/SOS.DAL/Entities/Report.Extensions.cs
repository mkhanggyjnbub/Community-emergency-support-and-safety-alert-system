namespace SOS.DAL.Entities;
public partial class Report
{
    public Guid? SosRequestId { get; set; }
    public string? ImageUrl { get; set; }
    public virtual SosRequest? SosRequest { get; set; }
}
