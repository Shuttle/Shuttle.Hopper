using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IStartupMiddleware : IMiddleware<StartupState>
{
    Task<bool> InvokeAsync(StartupState state, CancellationToken cancellationToken = default);
}

/// <summary>
///     Starts the bus: configures the transports and starts the processor thread pools.
/// </summary>
public class StartupMiddleware(IServiceProvider serviceProvider) : Middleware<StartupState>(serviceProvider), IStartupMiddleware;
