using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Streams;

namespace Shuttle.Hopper;

public interface ISendTransportMessageMiddleware : IMiddleware<DispatchTransportMessageState>;

/// <summary>
///     Sends the serialized transport message to its recipient, or to the outbox when there is one.
/// </summary>
public class SendTransportMessageMiddleware(IBusConfiguration busConfiguration, ITransportService transportService) : ISendTransportMessageMiddleware
{
    private readonly IBusConfiguration _busConfiguration = Guard.AgainstNull(busConfiguration);
    private readonly ITransportService _transportService = Guard.AgainstNull(transportService);

    public async Task InvokeAsync(IMiddlewareContext<DispatchTransportMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var transportMessage = Guard.AgainstNull(state.TransportMessage);

        Guard.AgainstEmpty(transportMessage.RecipientInboxWorkTransportUri);

        var transport = !_busConfiguration.HasOutbox()
            ? await _transportService.GetAsync(transportMessage.RecipientInboxWorkTransportUri, cancellationToken).ConfigureAwait(false)
            : Guard.AgainstNull(_busConfiguration.Outbox!.WorkTransport);

        await using (var stream = await Guard.AgainstNull(state.TransportMessageStream).CopyAsync(cancellationToken).ConfigureAwait(false))
        {
            await transport.SendAsync(stream, context, cancellationToken).ConfigureAwait(false);
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
