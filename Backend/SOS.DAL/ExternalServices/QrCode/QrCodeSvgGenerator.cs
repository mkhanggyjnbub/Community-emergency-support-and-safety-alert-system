using QRCoder;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.QrCode;

public sealed class QrCodeSvgGenerator : IQrCodeGenerator
{
    public string GenerateSvg(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(value, QRCodeGenerator.ECCLevel.Q);
        return new SvgQRCode(data).GetGraphic(8);
    }
}
