using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Reflection;
using Shuttle.Serialization;

namespace Shuttle.Hopper;

public interface IDeserializeMessageMiddleware : IMiddleware<InboxMessageState>;

public class DeserializeMessageMiddleware(IOptions<HopperOptions> hopperOptions, ISerializer serializer) : IDeserializeMessageMiddleware
{
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);
    private readonly ISerializer _serializer = Guard.AgainstNull(serializer);

    public async Task InvokeAsync(IMiddlewareContext<InboxMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var transportMessage = Guard.AgainstNull(state.TransportMessage);

        object message;

        try
        {
            var data = transportMessage.Message;

            using var stream = new MemoryStream(data, 0, data.Length, false, true);

            message = await _serializer.DeserializeAsync(Guard.AgainstNull(Type.GetType(Guard.AgainstNull(transportMessage.AssemblyQualifiedName), true, true)), stream, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            var workTransport = state.WorkTransport;
            var errorTransport = state.ErrorTransport;
            var receivedMessage = state.ReceivedMessage;

            await _hopperOptions.MessageDeserializationException.InvokeAsync(new(workTransport, errorTransport, ex, context), cancellationToken);

            if (errorTransport == null || receivedMessage == null || workTransport.Type == TransportType.Stream)
            {
                throw;
            }

            transportMessage.RegisterFailure(ex.AllMessages(), TimeSpan.Zero);

            await using (var stream = await _serializer.SerializeAsync(transportMessage, cancellationToken).ConfigureAwait(false))
            {
                await errorTransport.SendAsync(stream, context, cancellationToken).ConfigureAwait(false);
            }

            await workTransport.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);

            context.Abort();

            return;
        }

        state.MessageDeserialized(message);

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
