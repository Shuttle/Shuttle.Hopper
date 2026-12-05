using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Streams;

namespace Shuttle.Hopper;

public interface ISendOutboxMessageMiddleware : IMiddleware<IReceivedMessageState>;

/// <summary>
///     Sends a message that was received from the outbox to its recipient.
/// </summary>
public class SendOutboxMessageMiddleware(ITransportService transportService) : ISendOutboxMessageMiddleware
{
    private readonly ITransportService _transportService = Guard.AgainstNull(transportService);

    public async Task InvokeAsync(IMiddlewareContext<IReceivedMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var transportMessage = Guard.AgainstNull(state.TransportMessage);
        var receivedMessage = Guard.AgainstNull(state.ReceivedMessage);

        Guard.AgainstEmpty(transportMessage.RecipientInboxWorkTransportUri);

        var transport = await _transportService.GetAsync(transportMessage.RecipientInboxWorkTransportUri, cancellationToken).ConfigureAwait(false);

        await using (var stream = await receivedMessage.Stream.CopyAsync(cancellationToken).ConfigureAwait(false))
        {
            await transport.SendAsync(stream, context, cancellationToken).ConfigureAwait(false);
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
