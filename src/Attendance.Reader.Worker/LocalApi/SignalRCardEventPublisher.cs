using Attendance.Contracts.Reader;
using Microsoft.AspNetCore.SignalR;

namespace Attendance.Reader.Worker.LocalApi;

public sealed class SignalRCardEventPublisher(IHubContext<CardEventsHub> hubContext) : ILocalCardEventPublisher
{
    public Task PublishAsync(CardPresentedMessage message, CancellationToken cancellationToken = default) =>
        hubContext.Clients.All.SendAsync("cardPresented", message, cancellationToken);
}
