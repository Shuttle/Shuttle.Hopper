using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class ResolvedTransport : ITransport
{
    private readonly ITransport _transport;

    public ResolvedTransport(ITransport transport, Uri uri)
    {
        _transport = Guard.AgainstNull(transport);
        Uri = new(Guard.AgainstNull(uri));
        Type = _transport.Type;
    }

    public TransportType Type { get; }
    public TransportUri Uri { get; }

    public Task SendAsync(Stream stream, IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        return _transport.SendAsync(stream, Guard.AgainstNull(context), cancellationToken);
    }

    public Task<ReceivedMessage?> ReceiveAsync(IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        return _transport.ReceiveAsync(Guard.AgainstNull(context), cancellationToken);
    }

    public ValueTask<bool> HasPendingAsync(CancellationToken cancellationToken = default)
    {
        return _transport.HasPendingAsync(cancellationToken);
    }

    public Task AcknowledgeAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        return _transport.AcknowledgeAsync(acknowledgementToken, Guard.AgainstNull(context), cancellationToken);
    }

    public Task ReleaseAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        return _transport.ReleaseAsync(acknowledgementToken, Guard.AgainstNull(context), cancellationToken);
    }
}