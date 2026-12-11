using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IAssembleMessageMiddleware : IMiddleware<TransportMessageState>;

/// <summary>
///     Creates the `TransportMessage` for the message.
/// </summary>
public class AssembleMessageMiddleware(IOptions<HopperOptions> hopperOptions, IBusConfiguration busConfiguration, IIdentityProvider identityProvider, ILogger<AssembleMessageMiddleware>? logger = null)
    : IAssembleMessageMiddleware
{
    private readonly IBusConfiguration _busConfiguration = Guard.AgainstNull(busConfiguration);
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);
    private readonly IIdentityProvider _identityProvider = Guard.AgainstNull(identityProvider);

    public async Task InvokeAsync(IMiddlewareContext<TransportMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var message = Guard.AgainstNull(state.Message);
        var transportMessageReceived = state.TransportMessageReceived;

        var identity = _identityProvider.Get();

        var transportMessage = new TransportMessage
        {
            SenderInboxWorkTransportUri = _busConfiguration.HasInbox()
                ? Guard.AgainstNull(_busConfiguration.Inbox!.WorkTransport).Uri.ToString()
                : string.Empty,
            PrincipalIdentityName = Guard.AgainstNull(Guard.AgainstNull(identity).Name),
            MessageType = Guard.AgainstEmpty(message.GetType().FullName),
            AssemblyQualifiedName = Guard.AgainstEmpty(message.GetType().AssemblyQualifiedName),
            SentAt = DateTimeOffset.UtcNow
        };

        if (transportMessageReceived != null)
        {
            transportMessage.MessageReceivedId = transportMessageReceived.MessageId;
            transportMessage.CorrelationId = transportMessageReceived.CorrelationId;
            transportMessage.Headers.AddRange(transportMessageReceived.Headers);
        }

        var transportMessageBuilder = new TransportMessageBuilder(transportMessage);

        state.TransportMessageBuilder?.Invoke(transportMessageBuilder);

        if (transportMessageBuilder.ShouldSendToSelf)
        {
            if (!_busConfiguration.HasInbox())
            {
                throw new InvalidOperationException(Resources.SendToSelfException);
            }

            var inbox = _busConfiguration.Inbox!;

            if (transportMessageBuilder.SelfInboxName != null)
            {
                if (_busConfiguration.AdditionalInboxes.TryGetValue(transportMessageBuilder.SelfInboxName, out var additionalInbox))
                {
                    inbox = additionalInbox;
                }
                else
                {
                    LogMessage.SendToSelfInboxNotFound(logger ?? NullLogger<AssembleMessageMiddleware>.Instance, transportMessageBuilder.SelfInboxName, transportMessage.MessageType);
                }
            }

            transportMessage.RecipientInboxWorkTransportUri = Guard.AgainstNull(inbox.WorkTransport).Uri.ToString();
        }

        if (transportMessageBuilder.InboxName != null)
        {
            if (!_busConfiguration.AdditionalInboxes.TryGetValue(transportMessageBuilder.InboxName, out var inbox))
            {
                throw new InvalidOperationException(string.Format(Resources.SendToInboxException, transportMessageBuilder.InboxName));
            }

            transportMessage.RecipientInboxWorkTransportUri = Guard.AgainstNull(inbox.WorkTransport).Uri.ToString();
        }

        if (transportMessageBuilder.ShouldReply)
        {
            if (transportMessageReceived == null || string.IsNullOrEmpty(transportMessageReceived.SenderInboxWorkTransportUri))
            {
                throw new InvalidOperationException(Resources.SendReplyException);
            }

            transportMessage.RecipientInboxWorkTransportUri = transportMessageReceived.SenderInboxWorkTransportUri;
        }

        if (transportMessage.IgnoreUntil > DateTimeOffset.UtcNow &&
            _busConfiguration.HasInbox() &&
            Guard.AgainstNull(_busConfiguration.Inbox!.WorkTransport).Type == TransportType.Stream)
        {
            throw new InvalidOperationException(Resources.DeferStreamException);
        }

        state.TransportMessageAssembled(transportMessage);

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
