using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IReceiveDeferredMessageMiddleware : IMiddleware<DeferredMessageState>;

/// <summary>
///     Receives the next message from the deferred transport; the invocation is aborted when there is no message.
/// </summary>
public class ReceiveDeferredMessageMiddleware : IReceiveDeferredMessageMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<DeferredMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var transport = Guard.AgainstNull(state.DeferredTransport);

        var receivedMessage = await transport.ReceiveAsync(context, cancellationToken).ConfigureAwait(false);

        if (receivedMessage == null)
        {
            context.Abort();

            return;
        }

        state.ReceivedMessage = receivedMessage;
        state.ReceivedTransport = transport;

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
