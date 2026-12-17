using QRCoder;

namespace Jeopardy.Server.Hosting;

public static class JoinCodeEndpoint
{
    /// <summary>
    /// Map the QR code that phones scan to join. It encodes the address the request came in on, which is the address
    /// the TV shows as text under it.
    /// </summary>
    public static void MapJoinCode(this IEndpointRouteBuilder app) =>
        app.MapGet("/join-code.svg", (HttpRequest request) =>
            Results.Text(JoinCodeSvg($"{request.Scheme}://{request.Host}/"), "image/svg+xml"));

    private static string JoinCodeSvg(string url)
    {
        using var data = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.M);
        return new SvgQRCode(data).GetGraphic(
            pixelsPerModule: 10,
            darkColorHex: "#000000",
            lightColorHex: "#ffffff",
            drawQuietZones: true,
            sizingMode: SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
