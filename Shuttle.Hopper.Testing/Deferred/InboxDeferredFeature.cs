using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.Testing;

/// <summary>
///     Captures the transport message that the inbox has deserialized, i.e. when the `IDeferTransportMessageMiddleware`
///     starts.
/// </summary>
public class InboxDeferredFeature : IDisposable
{
    private readonly MiddlewareOptions _middlewareOptions;

    public InboxDeferredFeature(IOptions<MiddlewareOptions> middlewareOptions)
    {
        _middlewareOptions = Guard.AgainstNull(Guard.AgainstNull(middlewareOptions).Value);

        _middlewareOptions.MiddlewareStarting += MiddlewareStarting;
    }

    public TransportMessage? TransportMessage { get; private set; }

    public void Dispose()
    {
        _middlewareOptions.MiddlewareStarting -= MiddlewareStarting;
    }

    private Task MiddlewareStarting(MiddlewareEventArgs eventArgs, CancellationToken cancellationToken)
    {
        if (eventArgs.Context.MiddlewareType == typeof(InboxMessageMiddleware) && eventArgs.MiddlewareType == typeof(IDeferTransportMessageMiddleware))
        {
            TransportMessage = Guard.AgainstNull(eventArgs.Context.GetTransportMessage());
        }

        return Task.CompletedTask;
    }
}
