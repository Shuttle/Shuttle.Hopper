using Shuttle.Contract;

namespace Shuttle.Hopper;

public class TransportMessageBuilder(TransportMessage transportMessage)
{
    private readonly TransportMessage _transportMessage = Guard.AgainstNull(transportMessage);

    public bool HasRecipient => !string.IsNullOrWhiteSpace(_transportMessage.RecipientInboxWorkTransportUri);

    public List<TransportHeader> Headers => _transportMessage.Headers;
    public bool ShouldReply { get; private set; }

    public bool ShouldSendToSelf { get; private set; }

    /// <summary>
    ///     The name of the additional inbox of this endpoint that a message sent to self should be sent to, if any.
    ///     When no additional inbox with this name has been configured the message is sent to the primary inbox.
    /// </summary>
    public string? SelfInboxName { get; private set; }

    /// <summary>
    ///     The name of the additional inbox of this endpoint that the message should be sent to, if any.
    /// </summary>
    public string? InboxName { get; private set; }

    public TransportMessageBuilder DeferUntil(DateTimeOffset ignoreUntil)
    {
        _transportMessage.IgnoreUntil = ignoreUntil;

        return this;
    }

    public TransportMessageBuilder DeferFor(TimeSpan delay)
    {
        _transportMessage.IgnoreUntil = DateTimeOffset.UtcNow.Add(delay);

        return this;
    }

    private void GuardAgainstMultipleRecipients()
    {
        if (!HasRecipient && !ShouldSendToSelf && !ShouldReply && InboxName == null)
        {
            return;
        }

        throw new InvalidOperationException(Resources.TransportMessageRecipientException);
    }

    public TransportMessageBuilder ToSelf()
    {
        GuardAgainstMultipleRecipients();

        ShouldSendToSelf = true;

        return this;
    }

    /// <summary>
    ///     Sends the message to the additional inbox of this endpoint with the given name.  If no additional inbox with
    ///     that name has been configured a warning is logged and the message is sent to the primary inbox.
    /// </summary>
    public TransportMessageBuilder ToSelf(string inboxName)
    {
        GuardAgainstMultipleRecipients();

        SelfInboxName = Guard.AgainstEmpty(inboxName);
        ShouldSendToSelf = true;

        return this;
    }

    public TransportMessageBuilder ToInbox(string name)
    {
        GuardAgainstMultipleRecipients();

        InboxName = Guard.AgainstEmpty(name);

        return this;
    }

    public TransportMessageBuilder AsReply()
    {
        GuardAgainstMultipleRecipients();

        ShouldReply = true;

        return this;
    }

    public TransportMessageBuilder ExpiresAt(DateTimeOffset expiresAt)
    {
        _transportMessage.ExpiresAt = expiresAt;

        return this;
    }

    public TransportMessageBuilder ExpiresIn(TimeSpan after)
    {
        _transportMessage.ExpiresAt = DateTimeOffset.UtcNow.Add(after);

        return this;
    }

    public TransportMessageBuilder WithCorrelationId(string correlationId)
    {
        _transportMessage.CorrelationId = correlationId;

        return this;
    }

    public TransportMessageBuilder WithPriority(int priority)
    {
        _transportMessage.Priority = priority;

        return this;
    }

    public TransportMessageBuilder WithRecipient(ITransport transport)
    {
        return WithRecipient(transport.Uri.ToString());
    }

    public TransportMessageBuilder WithRecipient(Uri uri)
    {
        return WithRecipient(uri.ToString());
    }

    public TransportMessageBuilder WithRecipient(string uri)
    {
        GuardAgainstMultipleRecipients();
        
        _transportMessage.RecipientInboxWorkTransportUri = Guard.AgainstEmpty(uri);

        return this;
    }

    public TransportMessageBuilder WithSender(ITransport transport)
    {
        return WithSender(transport.Uri.ToString());
    }

    public TransportMessageBuilder WithSender(Uri uri)
    {
        return WithSender(uri.ToString());
    }

    public TransportMessageBuilder WithSender(string uri)
    {
        _transportMessage.SenderInboxWorkTransportUri = uri;

        return this;
    }
}