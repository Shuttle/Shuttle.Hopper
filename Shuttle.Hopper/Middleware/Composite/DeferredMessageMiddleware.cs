using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IDeferredMessageMiddleware : IMiddleware<DeferredMessageState>
{
    Task<bool> InvokeAsync(DeferredMessageState state, CancellationToken cancellationToken = default);
}

/// <summary>
///     Returns the next deferred message, when it is due, to its work transport.
/// </summary>
public class DeferredMessageMiddleware(IServiceProvider serviceProvider) : Middleware<DeferredMessageState>(serviceProvider), IDeferredMessageMiddleware;
