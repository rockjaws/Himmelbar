using QRCoder;

namespace Himmelbar.StaffApp.Services;

/// <summary>
/// Generates the QR codes placed on the tables. Each code contains the guest app's URL with the
/// table's QR value, e.g. https://.../menu?table=terrace-04 (wireframe "QR-Kode Scan").
/// </summary>
public class QrCodeService(IConfiguration configuration)
{
    /// <summary>The URL guests open when they scan the table's QR code.</summary>
    public string GetTableUrl(string qrCode)
    {
        var customerAppUrl = (configuration["CustomerApp:PublicUrl"] ?? "http://localhost:5219").TrimEnd('/');
        return $"{customerAppUrl}/menu?table={Uri.EscapeDataString(qrCode)}";
    }

    /// <summary>Returns the QR code as a PNG data URI that can be used directly in an img tag.</summary>
    public string GetQrCodeImage(string url)
    {
        using var generator = new QRCodeGenerator();
        // Error correction level Q (25%) keeps the code readable even if the sticker gets a bit worn.
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(10);
        return $"data:image/png;base64,{Convert.ToBase64String(png)}";
    }
}
