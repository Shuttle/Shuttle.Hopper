using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Reflection;

namespace Shuttle.Hopper;

public interface IDisposeTransportsMiddleware : IMiddleware<ShutdownState>;

public class DisposeTransportsMiddleware(ITransportService transportService) : IDisposeTransportsMiddleware
{
    private readonly ITransportService _transportService = Guard.AgainstNull(transportService);

    public async Task InvokeAsync(IMiddlewareContext<ShutdownState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        await _transportService.TryDisposeAsync().ConfigureAwait(false);

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
