using Shuttle.Middleware;

namespace Shuttle.Hopper;

/// <remarks>
///     The `IMiddlewareContext` is that of the middleware invocation in which the operation is performed; the
///     `TransportMessage` of the invocation is available using `context.GetTransportMessage()`.
/// </remarks>
public interface ITransport
{
    TransportType Type { get; }
    TransportUri Uri { get; }
    ValueTask<bool> HasPendingAsync(CancellationToken cancellationToken = default);
    Task AcknowledgeAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default);
    Task<ReceivedMessage?> ReceiveAsync(IMiddlewareContext context, CancellationToken cancellationToken = default);
    Task ReleaseAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default);
    Task SendAsync(Stream stream, IMiddlewareContext context, CancellationToken cancellationToken = default);
}
