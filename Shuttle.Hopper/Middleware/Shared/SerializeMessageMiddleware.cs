using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Serialization;
using Shuttle.Streams;

namespace Shuttle.Hopper;

public interface ISerializeMessageMiddleware : IMiddleware<IMessageState>;

public class SerializeMessageMiddleware(ISerializer serializer) : ISerializeMessageMiddleware
{
    private readonly ISerializer _serializer = Guard.AgainstNull(serializer);

    public async Task InvokeAsync(IMiddlewareContext<IMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var message = Guard.AgainstNull(state.Message);
        var transportMessage = Guard.AgainstNull(state.TransportMessage);

        await using (var stream = await _serializer.SerializeAsync(message, cancellationToken).ConfigureAwait(false))
        {
            transportMessage.Message = await stream.ToBytesAsync().ConfigureAwait(false);
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
