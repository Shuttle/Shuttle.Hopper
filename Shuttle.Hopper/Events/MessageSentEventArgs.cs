using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class MessageSentEventArgs(ITransport transport, Stream stream, IMiddlewareContext context) : MiddlewareContextEventArgs(context)
{
    public Stream Stream { get; } = Guard.AgainstNull(stream);
    public ITransport Transport { get; } = Guard.AgainstNull(transport);
}
