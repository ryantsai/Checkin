using Attendance.Contracts.Reader;

namespace Attendance.Reader.Worker.LocalApi;

public interface ILocalCardEventPublisher
{
    Task PublishAsync(CardPresentedMessage message, CancellationToken cancellationToken = default);
}
