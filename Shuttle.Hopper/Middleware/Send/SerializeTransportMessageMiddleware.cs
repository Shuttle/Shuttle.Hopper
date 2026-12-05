using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Serialization;

namespace Shuttle.Hopper;

public interface ISerializeTransportMessageMiddleware : IMiddleware<DispatchTransportMessageState>;

public class SerializeTransportMessageMiddleware(ISerializer serializer) : ISerializeTransportMessageMiddleware
{
    private readonly ISerializer _serializer = Guard.AgainstNull(serializer);

    public async Task InvokeAsync(IMiddlewareContext<DispatchTransportMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;

        await using var stream = await _serializer.SerializeAsync(Guard.AgainstNull(state.TransportMessage), cancellationToken).ConfigureAwait(false);

        state.TransportMessageStream = stream;

        try
        {
            await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            state.TransportMessageStream = null;
        }
    }
}
