namespace Attendance.Kiosk.Services;

public sealed record KioskRuntimeOptions(
    Uri ReaderServiceUri,
    bool TestMode,
    int SupportedProtocolVersion,
    TimeSpan StatusRefreshInterval,
    string? PairingToken = null)
{
    public static KioskRuntimeOptions FromConfiguration(
        IConfiguration configuration,
        string hostBaseAddress)
    {
        var configuredUrl = configuration["Kiosk:ReaderServiceUrl"];
        if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out var readerServiceUri)
            || readerServiceUri.Scheme is not ("http" or "https")
            || !IsLoopback(readerServiceUri.Host))
        {
            readerServiceUri = new Uri("http://127.0.0.1:47621/", UriKind.Absolute);
        }

        var testMode = bool.TryParse(configuration["Kiosk:TestMode"], out var configuredTestMode)
            && configuredTestMode;
        var protocolVersion = int.TryParse(configuration["Kiosk:SupportedProtocolVersion"], out var configuredProtocol)
            ? Math.Max(1, configuredProtocol)
            : 1;
        var refreshSeconds = int.TryParse(configuration["Kiosk:StatusRefreshSeconds"], out var configuredRefresh)
            ? Math.Clamp(configuredRefresh, 3, 120)
            : 10;
        var pairingToken = configuration["Kiosk:PairingToken"]?.Trim();

        return new KioskRuntimeOptions(
            readerServiceUri,
            testMode,
            protocolVersion,
            TimeSpan.FromSeconds(refreshSeconds),
            string.IsNullOrWhiteSpace(pairingToken) ? null : pairingToken);
    }

    private static bool IsLoopback(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || System.Net.IPAddress.TryParse(host, out var address) && System.Net.IPAddress.IsLoopback(address);
}
