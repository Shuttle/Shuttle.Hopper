using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class DeserializationExceptionEventArgs(ITransport workTransport, ITransport? errorTransport, Exception exception, IMiddlewareContext context)
    : MiddlewareContextEventArgs(context)
{
    public ITransport? ErrorTransport { get; } = errorTransport;
    public Exception Exception { get; } = exception;
    public ITransport WorkTransport { get; } = workTransport;
}
