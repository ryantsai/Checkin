using System.Net;
using System.Security.Cryptography;
using System.Text;
using Attendance.Reader.Worker.Configuration;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Worker.LocalApi;

/// <summary>
/// Applies the loopback boundary and the kiosk pairing boundary before an
/// endpoint or SignalR transport is allowed to process a request.
/// </summary>
public sealed class ReaderLocalApiSecurityMiddleware(
    RequestDelegate next,
    IOptions<ReaderLocalApiOptions> options,
    ILogger<ReaderLocalApiSecurityMiddleware> logger)
{
    private readonly ReaderLocalApiOptions localOptions = options.Value;

    public async Task InvokeAsync(HttpContext context)
    {
        if (!ReaderLocalApiSecurity.IsAllowedHost(context.Request, localOptions))
        {
            logger.LogWarning("Rejected reader request with disallowed host {Host}", context.Request.Host.Host);
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        if (!ReaderLocalApiSecurity.IsAllowedOrigin(context.Request, localOptions.AllowedOrigins))
        {
            logger.LogWarning("Rejected reader request with disallowed origin");
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        // CORS preflight cannot carry the pairing header. CORS still limits
        // which origins may perform the subsequent authenticated request.
        if (context.Request.Method != HttpMethods.Options
            && ReaderLocalApiSecurity.RequiresPairing(context.Request)
            && !ReaderLocalApiSecurity.HasValidPairingToken(context, localOptions.PairingToken))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await next(context);
    }
}

public static class ReaderLocalApiSecurity
{
    private const string PairingHeader = "X-Reader-Pairing-Token";

    public static bool RequiresPairing(HttpRequest request) =>
        request.Path.StartsWithSegments("/api/v1/reader", StringComparison.OrdinalIgnoreCase)
        || request.Path.StartsWithSegments("/hubs/card-events", StringComparison.OrdinalIgnoreCase);

    public static bool HasValidPairingToken(HttpContext context, string? configuredToken)
    {
        if (string.IsNullOrWhiteSpace(configuredToken))
        {
            // Development installations may intentionally omit pairing. A
            // production deployment must provision a token before exposure.
            return true;
        }

        if (!context.Request.Headers.TryGetValue(PairingHeader, out var supplied))
        {
            return false;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(configuredToken);
        var suppliedBytes = Encoding.UTF8.GetBytes(supplied.ToString());
        return expectedBytes.Length == suppliedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
    }

    public static bool IsAllowedHost(HttpRequest request, ReaderLocalApiOptions options)
    {
        var host = request.Host.Host;
        if (string.IsNullOrWhiteSpace(host) || !IsLoopback(host))
        {
            return false;
        }

        return options.AllowedHosts.Any(allowed =>
            string.Equals(host, NormalizeHost(allowed), StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsAllowedOrigin(HttpRequest request, IReadOnlyCollection<string> allowedOrigins)
    {
        if (!request.Headers.TryGetValue("Origin", out var origins)
            || string.IsNullOrWhiteSpace(origins.ToString()))
        {
            return true;
        }

        var origin = origins.ToString().Trim();
        return allowedOrigins.Any(allowed =>
            string.Equals(CanonicalOrigin(allowed), CanonicalOrigin(origin), StringComparison.Ordinal));
    }

    public static bool IsLoopback(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);

    public static string NormalizeHost(string host)
    {
        host = host.Trim();
        if (Uri.TryCreate($"http://{host}", UriKind.Absolute, out var uri))
        {
            return uri.Host.Trim('[', ']');
        }

        return host.Trim('[', ']');
    }

    public static string CanonicalOrigin(string origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || !string.IsNullOrEmpty(uri.UserInfo)
            || uri.AbsolutePath is not ("" or "/")
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            return string.Empty;
        }

        return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
    }
}
