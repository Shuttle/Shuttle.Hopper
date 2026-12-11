using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IMessageHandlerInvoker
{
    /// <returns>`true` when a message handler has been invoked for the message in the state; else `false`.</returns>
    ValueTask<bool> InvokeAsync(IMiddlewareContext<IInboxMessageState> context, CancellationToken cancellationToken = default);
}
