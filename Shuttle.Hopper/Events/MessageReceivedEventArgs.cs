using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class MessageReceivedEventArgs(ITransport transport, ReceivedMessage receivedMessage, IMiddlewareContext context) : MiddlewareContextEventArgs(context)
{
    public ReceivedMessage ReceivedMessage { get; } = Guard.AgainstNull(receivedMessage);
    public ITransport Transport { get; } = Guard.AgainstNull(transport);
}
