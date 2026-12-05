using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class HandlerExceptionEventArgs(TransportMessage transportMessage, object message, Exception exception, IMiddlewareContext context)
    : MiddlewareContextEventArgs(context)
{
    public Exception Exception { get; } = exception;
    public object Message { get; } = message;
    public TransportMessage TransportMessage { get; } = transportMessage;
}
