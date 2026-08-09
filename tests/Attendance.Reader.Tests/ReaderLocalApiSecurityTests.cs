using Attendance.Reader.Worker.Configuration;
using Attendance.Reader.Worker.LocalApi;
using Microsoft.AspNetCore.Http;

namespace Attendance.Reader.Tests;

public sealed class ReaderLocalApiSecurityTests
{
    [Fact]
    public void Host_and_origin_checks_are_exact_and_loopback_only()
    {
        var options = new ReaderLocalApiOptions
        {
            AllowedHosts = ["127.0.0.1", "localhost"],
            AllowedOrigins = ["https://localhost:7059"]
        };
        var context = new DefaultHttpContext();
        context.Request.Host = new HostString("127.0.0.1", 47621);
        context.Request.Headers.Origin = "https://localhost:7059";

        Assert.True(ReaderLocalApiSecurity.IsAllowedHost(context.Request, options));
        Assert.True(ReaderLocalApiSecurity.IsAllowedOrigin(context.Request, options.AllowedOrigins));

        context.Request.Host = new HostString("127.0.0.2", 47621);
        Assert.False(ReaderLocalApiSecurity.IsAllowedHost(context.Request, options));
        context.Request.Host = new HostString("127.0.0.1", 47621);
        context.Request.Headers.Origin = "https://localhost:7059.evil.example";
        Assert.False(ReaderLocalApiSecurity.IsAllowedOrigin(context.Request, options.AllowedOrigins));
    }

    [Fact]
    public void Pairing_token_uses_constant_time_exact_match()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Reader-Pairing-Token"] = "secret-token";

        Assert.True(ReaderLocalApiSecurity.HasValidPairingToken(context, "secret-token"));
        Assert.False(ReaderLocalApiSecurity.HasValidPairingToken(context, "secret-token-2"));
        Assert.False(ReaderLocalApiSecurity.HasValidPairingToken(new DefaultHttpContext(), "secret-token"));
        Assert.True(ReaderLocalApiSecurity.HasValidPairingToken(new DefaultHttpContext(), null));
    }
}
