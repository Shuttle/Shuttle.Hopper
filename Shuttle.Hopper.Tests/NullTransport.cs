using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.Tests;

public class NullTransport(HopperOptions hopperOptions, Uri uri) : ITransport
{
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(hopperOptions);

    public TransportType Type { get; } = TransportType.Queue;
    public TransportUri Uri { get; } = new(uri);

    public async Task SendAsync(Stream stream, IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        await _hopperOptions.MessageSent.InvokeAsync(new(this, stream, context), cancellationToken).ConfigureAwait(false);
    }

    public async Task<ReceivedMessage?> ReceiveAsync(IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        await _hopperOptions.MessageReceived.InvokeAsync(new(this, new(Stream.Null, "token"), context), cancellationToken).ConfigureAwait(false);

        return null;
    }

    public async ValueTask<bool> HasPendingAsync(CancellationToken cancellationToken = default)
    {
        await _hopperOptions.TransportOperation.InvokeAsync(new(this, "HasPendingAsync"), cancellationToken).ConfigureAwait(false);

        return false;
    }

    public async Task AcknowledgeAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        await _hopperOptions.MessageAcknowledged.InvokeAsync(new(this, acknowledgementToken, context), cancellationToken).ConfigureAwait(false);
    }

    public async Task ReleaseAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        await _hopperOptions.MessageReleased.InvokeAsync(new(this, acknowledgementToken, context), cancellationToken).ConfigureAwait(false);
    }
}