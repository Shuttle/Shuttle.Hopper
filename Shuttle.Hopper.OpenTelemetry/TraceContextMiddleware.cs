using System.Diagnostics;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.OpenTelemetry;

public interface ITraceContextMiddleware : IMiddleware<ITransportMessageState>;

/// <summary>
///     Send side: inserted after the `IAssembleMessageMiddleware`.  The outgoing `TransportMessage` now exists (with its
///     `Headers`), so this is the last point before it is serialized and dispatched where it can still be stamped with the
///     trace context that is current right now, whether that is an ambient Activity from an ASP.NET Core request, a
///     caller's own span, or nothing at all.
/// </summary>
public class TraceContextMiddleware : ITraceContextMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<ITransportMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var transportMessage = Guard.AgainstNull(context).State.TransportMessage;

        if (transportMessage != null)
        {
            TraceContext.Inject(transportMessage.Headers, Activity.Current);
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
