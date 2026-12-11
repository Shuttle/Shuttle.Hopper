using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IAcknowledgeMessageMiddleware : IMiddleware<IReceivedMessageState>;

/// <summary>
///     Acknowledges the received message on the work transport once all the middleware that precede it have completed.
/// </summary>
public class AcknowledgeMessageMiddleware : IAcknowledgeMessageMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<IReceivedMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var acknowledgementToken = Guard.AgainstNull(state.ReceivedMessage).AcknowledgementToken;

        await Guard.AgainstNull(state.WorkTransport).AcknowledgeAsync(acknowledgementToken, context, cancellationToken).ConfigureAwait(false);

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
