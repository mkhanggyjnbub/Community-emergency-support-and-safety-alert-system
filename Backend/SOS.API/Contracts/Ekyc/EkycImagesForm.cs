namespace SOS.API.Contracts.Ekyc;
public sealed class EkycImagesForm
{
    public IFormFile? FrontImage { get; set; }
    public IFormFile? BackImage { get; set; }
    public IFormFile? SelfieImage { get; set; }
}
