using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Streams;

namespace Shuttle.Hopper;

public interface IDeferTransportMessageMiddleware : IMiddleware<IInboxMessageState>;

/// <summary>
///     Moves a transport message that should be ignored until a later date/time to the deferred transport, or back to
///     the work transport when there is no deferred transport, and aborts the invocation.
/// </summary>
public class DeferTransportMessageMiddleware(IOptions<HopperOptions> hopperOptions, IDeferredMessageProcessorContext deferredMessageProcessorContext) : IDeferTransportMessageMiddleware
{
    private readonly IDeferredMessageProcessorContext _deferredMessageProcessorContext = Guard.AgainstNull(deferredMessageProcessorContext);
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);

    public async Task InvokeAsync(IMiddlewareContext<IInboxMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var transportMessage = Guard.AgainstNull(state.TransportMessage);
        var workTransport = Guard.AgainstNull(state.WorkTransport);

        if (!transportMessage.IsIgnoring() || workTransport.Type == TransportType.Stream)
        {
            await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);

            return;
        }

        var receivedMessage = Guard.AgainstNull(state.ReceivedMessage);
        var deferredTransport = state.DeferredTransport;

        await using (var stream = await receivedMessage.Stream.CopyAsync(cancellationToken).ConfigureAwait(false))
        {
            if (deferredTransport == null)
            {
                await workTransport.SendAsync(stream, context, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await deferredTransport.SendAsync(stream, context, cancellationToken).ConfigureAwait(false);

                await (state.DeferredMessageProcessorContext ?? _deferredMessageProcessorContext).MessageDeferredAsync(transportMessage.IgnoreUntil, cancellationToken).ConfigureAwait(false);
            }
        }

        await workTransport.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);

        await _hopperOptions.TransportMessageDeferred.InvokeAsync(new(transportMessage), cancellationToken);

        context.Abort();
    }
}
