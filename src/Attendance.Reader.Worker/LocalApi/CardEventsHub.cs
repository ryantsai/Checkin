using Microsoft.AspNetCore.SignalR;
using Attendance.Reader.Worker.Configuration;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Worker.LocalApi;

public sealed class CardEventsHub(IOptions<ReaderLocalApiOptions> options) : Hub
{
    public override Task OnConnectedAsync()
    {
        var httpContext = Context.GetHttpContext();
        if (httpContext is null || !ReaderLocalApiSecurity.HasValidPairingToken(httpContext, options.Value.PairingToken))
        {
            Context.Abort();
            return Task.CompletedTask;
        }

        return base.OnConnectedAsync();
    }
}
