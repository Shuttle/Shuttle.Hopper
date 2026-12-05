using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IProcessDeferredMessageMiddleware : IMiddleware<DeferredMessageState>;

/// <summary>
///     Returns a deferred message that is due to its work transport, else releases it back to the deferred transport.
/// </summary>
public class ProcessDeferredMessageMiddleware(IOptions<HopperOptions> hopperOptions) : IProcessDeferredMessageMiddleware
{
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);

    public async Task InvokeAsync(IMiddlewareContext<DeferredMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var transportMessage = Guard.AgainstNull(state.TransportMessage);
        var receivedMessage = Guard.AgainstNull(state.ReceivedMessage);
        var deferredTransport = Guard.AgainstNull(state.DeferredTransport);

        if (transportMessage.IsIgnoring())
        {
            await deferredTransport.ReleaseAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);

            state.DeferredMessageReturned = false;
        }
        else
        {
            var targetTransport = state.FindAdditionalInboxWorkTransport(transportMessage.RecipientInboxWorkTransportUri) ?? state.WorkTransport;

            await targetTransport.SendAsync(receivedMessage.Stream, context, cancellationToken).ConfigureAwait(false);
            await deferredTransport.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);

            state.DeferredMessageReturned = true;

            await _hopperOptions.DeferredMessageReturned.InvokeAsync(new(context), cancellationToken);
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
