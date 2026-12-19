using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using QRCoder;

namespace Jeopardy.Server.Hosting;

public static class JoinEndpoints
{
    /// <summary>
    /// Map the address that phones go to to join, as text and as the QR code shown on the board.
    /// </summary>
    public static void MapJoinEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/join-address", (HttpRequest request) => Results.Text(JoinAddress(request.Host)));
        app.MapGet("/join-code.svg", (HttpRequest request) =>
            Results.Text(JoinCodeSvg($"{request.Scheme}://{JoinAddress(request.Host)}/"), "image/svg+xml"));
    }

    // Use the local network address if it would otherwise be a loopback address 
    private static string JoinAddress(HostString host) =>
        IsLoopback(host.Host) && LocalNetworkAddress() is { } address
            ? (host.Port is { } port ? new HostString(address.ToString(), port) : new HostString(address.ToString())).ToUriComponent()
            : host.ToUriComponent();

    private static bool IsLoopback(string host) =>
        host == "localhost" || (IPAddress.TryParse(host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address));

    // The interface with a default gateway is the one on the local network
    private static IPAddress? LocalNetworkAddress() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up)
            .Select(n => n.GetIPProperties())
            .Where(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
            .SelectMany(p => p.UnicastAddresses)
            .Select(a => a.Address)
            .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);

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
