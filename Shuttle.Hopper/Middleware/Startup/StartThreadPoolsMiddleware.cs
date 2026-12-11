using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IStartThreadPoolsMiddleware : IMiddleware<StartupState>;

public class StartThreadPoolsMiddleware : IStartThreadPoolsMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<StartupState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        foreach (var threadPool in Guard.AgainstNull(context).State.GetThreadPoolsInStartOrder())
        {
            await threadPool.StartAsync(cancellationToken).ConfigureAwait(false);
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
