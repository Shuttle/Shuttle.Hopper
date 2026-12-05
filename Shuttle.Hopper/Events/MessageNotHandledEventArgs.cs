using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class MessageNotHandledEventArgs(ITransport transport, IMiddlewareContext context, TransportMessage transportMessage, object message)
    : MiddlewareContextEventArgs(context)
{
    public ITransport Transport { get; } = Guard.AgainstNull(transport);
    public object Message { get; } = Guard.AgainstNull(message);
    public TransportMessage TransportMessage { get; } = Guard.AgainstNull(transportMessage);
}
