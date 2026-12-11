using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class MessageAcknowledgedEventArgs(ITransport transport, object acknowledgementToken, IMiddlewareContext context) : MiddlewareContextEventArgs(context)
{
    public object AcknowledgementToken { get; } = Guard.AgainstNull(acknowledgementToken);
    public ITransport Transport { get; } = Guard.AgainstNull(transport);
}
