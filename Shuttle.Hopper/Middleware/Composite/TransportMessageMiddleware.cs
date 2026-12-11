using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface ITransportMessageMiddleware : IMiddleware<TransportMessageState>
{
    Task<bool> InvokeAsync(TransportMessageState state, CancellationToken cancellationToken = default);
}

/// <summary>
///     Creates the `TransportMessage` for a message.
/// </summary>
public class TransportMessageMiddleware(IServiceProvider serviceProvider) : Middleware<TransportMessageState>(serviceProvider), ITransportMessageMiddleware;
