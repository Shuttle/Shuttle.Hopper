using Shuttle.Contract;

namespace Shuttle.Hopper;

/// <summary>
///     The state of the `DeferredMessageMiddleware`.  Due deferred messages are returned to the given additional inbox work
///     transport that matches their recipient, else to the inbox's work transport.
/// </summary>
public class DeferredMessageState(IInboxConfiguration inboxConfiguration, IEnumerable<ITransport> additionalInboxWorkTransports)
    : ReceivedMessageState(Guard.AgainstNull(Guard.AgainstNull(inboxConfiguration).WorkTransport), inboxConfiguration.ErrorTransport)
{
    public ITransport DeferredTransport { get; } = Guard.AgainstNull(inboxConfiguration.DeferredTransport);
    public IReadOnlyList<ITransport> AdditionalInboxWorkTransports { get; } = Guard.AgainstNull(additionalInboxWorkTransports).ToList().AsReadOnly();

    /// <summary>
    ///     Whether the deferred message has been returned to its work transport.
    /// </summary>
    public bool DeferredMessageReturned { get; private set; }

    public ITransport? FindAdditionalInboxWorkTransport(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out var candidate))
        {
            return null;
        }

        return AdditionalInboxWorkTransports.FirstOrDefault(transport => transport.Uri.Uri.Equals(candidate));
    }

    /// <summary>
    ///     Records that the deferred message has been returned to its work transport.
    /// </summary>
    public void MessageReturned()
    {
        DeferredMessageReturned = true;
    }

    /// <summary>
    ///     Clears the state as though nothing had been received, e.g. when the message was released back to the deferred
    ///     transport without having been evaluated.
    /// </summary>
    public void Reset()
    {
        ClearReceivedMessage();

        DeferredMessageReturned = false;
    }
}
