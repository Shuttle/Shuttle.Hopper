using Shuttle.Contract;

namespace Shuttle.Hopper;

public class MessageSender(ITransportMessageMiddleware transportMessageMiddleware, IDispatchTransportMessageMiddleware dispatchTransportMessageMiddleware, IMessageSenderContext messageSenderContext, ISubscriptionService subscriptionService)
    : IMessageSender
{
    private readonly IDispatchTransportMessageMiddleware _dispatchTransportMessageMiddleware = Guard.AgainstNull(dispatchTransportMessageMiddleware);
    private readonly IMessageSenderContext _messageSenderContext = Guard.AgainstNull(messageSenderContext);
    private readonly ISubscriptionService _subscriptionService = Guard.AgainstNull(subscriptionService);
    private readonly ITransportMessageMiddleware _transportMessageMiddleware = Guard.AgainstNull(transportMessageMiddleware);

    public async Task DispatchAsync(TransportMessage transportMessage, CancellationToken cancellationToken = default)
    {
        await _dispatchTransportMessageMiddleware.InvokeAsync(new(Guard.AgainstNull(transportMessage), _messageSenderContext.TransportMessage), cancellationToken).ConfigureAwait(false);
    }

    public async Task<IEnumerable<TransportMessage>> PublishAsync(object message, Action<TransportMessageBuilder>? builder = null, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(message);

        var subscribers = (await _subscriptionService.GetSubscribedUrisAsync(message, cancellationToken).ConfigureAwait(false)).ToList();

        if (subscribers.Count > 0)
        {
            var transportMessage = await GetTransportMessageAsync(message, builder, cancellationToken).ConfigureAwait(false);

            var result = new List<TransportMessage>(subscribers.Count);

            foreach (var subscriber in subscribers)
            {
                transportMessage.RecipientInboxWorkTransportUri = subscriber;

                await DispatchAsync(transportMessage, cancellationToken).ConfigureAwait(false);

                result.Add(transportMessage);
            }

            return result;
        }

        return [];
    }

    public async Task<TransportMessage> SendAsync(object message, Action<TransportMessageBuilder>? builder = null, CancellationToken cancellationToken = default)
    {
        var transportMessage = await GetTransportMessageAsync(message, builder, cancellationToken).ConfigureAwait(false);

        await DispatchAsync(transportMessage, cancellationToken).ConfigureAwait(false);

        return transportMessage;
    }

    private async Task<TransportMessage> GetTransportMessageAsync(object message, Action<TransportMessageBuilder>? builder, CancellationToken cancellationToken)
    {
        var state = new TransportMessageState(Guard.AgainstNull(message), builder, _messageSenderContext.TransportMessage);

        await _transportMessageMiddleware.InvokeAsync(state, cancellationToken).ConfigureAwait(false);

        return Guard.AgainstNull(state.TransportMessage);
    }
}