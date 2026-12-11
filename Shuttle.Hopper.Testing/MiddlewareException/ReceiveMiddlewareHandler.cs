namespace Shuttle.Hopper.Testing;

public class ReceiveMiddlewareHandler : IMessageHandler<ReceiveMiddlewareCommand>
{
    public Task HandleAsync(ReceiveMiddlewareCommand message, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}