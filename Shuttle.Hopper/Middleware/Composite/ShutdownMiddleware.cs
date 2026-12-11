using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IShutdownMiddleware : IMiddleware<ShutdownState>
{
    Task<bool> InvokeAsync(ShutdownState state, CancellationToken cancellationToken = default);
}

/// <summary>
///     Stops the bus: disposes the transports.
/// </summary>
public class ShutdownMiddleware(IServiceProvider serviceProvider) : Middleware<ShutdownState>(serviceProvider), IShutdownMiddleware;
