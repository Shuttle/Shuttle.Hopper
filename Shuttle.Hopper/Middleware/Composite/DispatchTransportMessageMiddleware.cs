using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IDispatchTransportMessageMiddleware : IMiddleware<DispatchTransportMessageState>
{
    Task<bool> InvokeAsync(DispatchTransportMessageState state, CancellationToken cancellationToken = default);
}

/// <summary>
///     Sends a `TransportMessage` to its recipient.
/// </summary>
public class DispatchTransportMessageMiddleware(IServiceProvider serviceProvider) : Middleware<DispatchTransportMessageState>(serviceProvider), IDispatchTransportMessageMiddleware;
