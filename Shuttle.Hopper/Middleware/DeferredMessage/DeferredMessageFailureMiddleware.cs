using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IDeferredMessageFailureMiddleware : IMiddleware<DeferredMessageState>;

/// <summary>
///     The outermost middleware of the deferred message processing: handles any exception raised by the middleware that
///     follow it.  Without this the exception is re-thrown out of `DeferredMessageMiddleware.InvokeAsync`, which means that
///     `DeferredMessageProcessor` never obtains a result from the `IDeferredMessageProcessorContext` and the processor
///     thread neither backs off nor releases the deferred message that is still in-flight.
/// </summary>
public class DeferredMessageFailureMiddleware : IDeferredMessageFailureMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<DeferredMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(context);

        try
        {
            await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            try
            {
                var state = context.State;
                var receivedMessage = state.ReceivedMessage;
                var deferredTransport = state.ReceivedTransport ?? state.DeferredTransport;

                if (receivedMessage != null)
                {
                    await deferredTransport.ReleaseAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);
                }

                // The message was returned to the deferred transport without having been evaluated, so the processor
                // context should treat this pass as though nothing was found; it will then apply the reset interval
                // instead of taking the message as the scan checkpoint.
                state.ReceivedMessage = null;
                state.DeferredMessageReturned = false;
                state.TransportMessage = null;
            }
            finally
            {
                context.Abort();
            }
        }
    }
}
