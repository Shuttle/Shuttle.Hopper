using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Platform;
using Shuttle.Serialization;
using Shuttle.Streams;

namespace Shuttle.Hopper;

public interface IDeserializeTransportMessageMiddleware : IMiddleware<ReceivedMessageState>;

public class DeserializeTransportMessageMiddleware(IOptions<HopperOptions> hopperOptions, ISerializer serializer, IEnvironmentService environmentService, IProcessService processService)
    : IDeserializeTransportMessageMiddleware
{
    private readonly IEnvironmentService _environmentService = Guard.AgainstNull(environmentService);
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);
    private readonly IProcessService _processService = Guard.AgainstNull(processService);
    private readonly ISerializer _serializer = Guard.AgainstNull(serializer);

    public async Task InvokeAsync(IMiddlewareContext<ReceivedMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var receivedMessage = Guard.AgainstNull(state.ReceivedMessage);

        // This middleware is shared between the inbox and deferred message middleware, so a corrupt message has to be
        // acknowledged against the transport it was received from and not against the work transport.
        var receivedTransport = state.ReceivedTransport ?? state.WorkTransport;

        TransportMessage transportMessage;

        try
        {
            await using var stream = await receivedMessage.Stream.CopyAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                transportMessage = (TransportMessage)await _serializer.DeserializeAsync(typeof(TransportMessage), stream, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                stream.Position = 0;

                var obsolete = (TransportMessageObsolete)await _serializer.DeserializeAsync(typeof(TransportMessageObsolete), stream, cancellationToken).ConfigureAwait(false);

                transportMessage = new()
                {
                    AssemblyQualifiedName = obsolete.AssemblyQualifiedName,
                    CorrelationId = obsolete.CorrelationId,
                    ExpiresAt = new(obsolete.ExpiryDate),
                    FailureMessages = obsolete.FailureMessages,
                    Headers = obsolete.Headers,
                    IgnoreUntil = new(obsolete.IgnoreTillDate),
                    Message = obsolete.Message,
                    MessageId = obsolete.MessageId,
                    MessageReceivedId = obsolete.MessageReceivedId,
                    MessageType = obsolete.MessageType,
                    PrincipalIdentityName = obsolete.PrincipalIdentityName,
                    Priority = obsolete.Priority,
                    RecipientInboxWorkTransportUri = obsolete.RecipientInboxWorkQueueUri,
                    SentAt = new(obsolete.SendDate),
                    SenderInboxWorkTransportUri = obsolete.SenderInboxWorkQueueUri
                };
            }
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            await _hopperOptions.TransportMessageDeserializationException.InvokeAsync(new(receivedTransport, state.ErrorTransport, ex, context), cancellationToken);

            if (!_hopperOptions.RemoveCorruptMessages)
            {
                if (!_environmentService.UserInteractive)
                {
                    _processService.GetCurrentProcess().Kill();
                }

                // The message remains on the transport: the failure middleware releases it.
                throw;
            }

            await receivedTransport.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);

            context.Abort();

            return;
        }

        state.TransportMessageDeserialized(transportMessage);

        transportMessage.AcceptInvariants();

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }

    private class TransportMessageObsolete
    {
        public string AssemblyQualifiedName { get; set; } = string.Empty;
        public string CompressionAlgorithm { get; set; } = string.Empty;
        public string CorrelationId { get; set; } = string.Empty;
        public string EncryptionAlgorithm { get; set; } = string.Empty;
        public DateTime ExpiryDate { get; set; } = DateTime.MaxValue;
        public List<string> FailureMessages { get; set; } = [];
        public List<TransportHeader> Headers { get; set; } = [];
        public DateTime IgnoreTillDate { get; set; } = DateTime.MinValue;
        public byte[] Message { get; set; } = null!;
        public Guid MessageId { get; set; } = Guid.NewGuid();
        public Guid MessageReceivedId { get; set; }
        public string MessageType { get; set; } = string.Empty;
        public string PrincipalIdentityName { get; set; } = string.Empty;
        public int Priority { get; set; }
        public string RecipientInboxWorkQueueUri { get; set; } = string.Empty;
        public DateTime SendDate { get; set; } = DateTime.UtcNow;
        public string SenderInboxWorkQueueUri { get; set; } = string.Empty;
    }
}
