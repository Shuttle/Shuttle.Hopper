using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IReceiveWorkMessageMiddleware : IMiddleware<ReceivedMessageState>;

/// <summary>
///     Receives the next message from the work transport; the invocation is aborted when there is no message.
/// </summary>
public class ReceiveWorkMessageMiddleware : IReceiveWorkMessageMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<ReceivedMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var transport = Guard.AgainstNull(state.WorkTransport);

        var receivedMessage = await transport.ReceiveAsync(context, cancellationToken).ConfigureAwait(false);

        if (receivedMessage == null)
        {
            context.Abort();

            return;
        }

        state.MessageReceived(receivedMessage, transport);

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
