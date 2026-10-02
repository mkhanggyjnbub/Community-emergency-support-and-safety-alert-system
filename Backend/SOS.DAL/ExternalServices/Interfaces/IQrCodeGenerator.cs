namespace SOS.DAL.ExternalServices.Interfaces;

public interface IQrCodeGenerator
{
    string GenerateSvg(string value);
}
