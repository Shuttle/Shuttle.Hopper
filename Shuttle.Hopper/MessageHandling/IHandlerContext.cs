using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IHandlerContext
{
    /// <summary>
    ///     The context of the inbox middleware invocation that is handling the message.
    /// </summary>
    IMiddlewareContext<IInboxMessageState> MiddlewareContext { get; }

    Task<IEnumerable<TransportMessage>> PublishAsync(object message, Action<TransportMessageBuilder>? builder = null, CancellationToken cancellationToken = default);
    Task<TransportMessage> SendAsync(object message, Action<TransportMessageBuilder>? builder = null, CancellationToken cancellationToken = default);
}

public interface IHandlerContext<out T> : IHandlerContext where T : class
{
    T Message { get; }
}
