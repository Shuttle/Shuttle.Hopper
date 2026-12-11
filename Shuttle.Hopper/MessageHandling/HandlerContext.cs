using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class HandlerContext<T>(IMessageSender messageSender, IMiddlewareContext<IInboxMessageState> context, T message) : IHandlerContext<T> where T : class
{
    private readonly IMessageSender _messageSender = Guard.AgainstNull(messageSender);

    public T Message { get; } = Guard.AgainstNull(message);

    public IMiddlewareContext<IInboxMessageState> MiddlewareContext { get; } = Guard.AgainstNull(context);

    public async Task<TransportMessage> SendAsync(object message, Action<TransportMessageBuilder>? builder = null, CancellationToken cancellationToken = default)
    {
        return await _messageSender.SendAsync(message, builder, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IEnumerable<TransportMessage>> PublishAsync(object message, Action<TransportMessageBuilder>? builder = null, CancellationToken cancellationToken = default)
    {
        return await _messageSender.PublishAsync(message, builder, cancellationToken).ConfigureAwait(false);
    }
}
