using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class MessageReleasedEventArgs(ITransport transport, object acknowledgementToken, IMiddlewareContext context) : MiddlewareContextEventArgs(context)
{
    public ITransport Transport { get; } = Guard.AgainstNull(transport);
    public object AcknowledgementToken { get; } = Guard.AgainstNull(acknowledgementToken);
}
