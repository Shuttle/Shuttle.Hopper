using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IStartThreadPoolsMiddleware : IMiddleware<StartupState>;

public class StartThreadPoolsMiddleware : IStartThreadPoolsMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<StartupState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;

        if (state.InboxThreadPool != null)
        {
            await state.InboxThreadPool.StartAsync(cancellationToken).ConfigureAwait(false);
        }

        foreach (var threadPool in state.AdditionalInboxThreadPools)
        {
            await threadPool.StartAsync(cancellationToken).ConfigureAwait(false);
        }

        if (state.OutboxThreadPool != null)
        {
            await state.OutboxThreadPool.StartAsync(cancellationToken).ConfigureAwait(false);
        }

        if (state.DeferredMessageThreadPool != null)
        {
            await state.DeferredMessageThreadPool.StartAsync(cancellationToken).ConfigureAwait(false);
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
