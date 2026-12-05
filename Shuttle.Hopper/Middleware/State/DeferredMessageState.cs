using Shuttle.Contract;

namespace Shuttle.Hopper;

public class DeferredMessageState : IReceivedMessageState
{
    private readonly List<ITransport> _additionalInboxWorkTransports;

    /// <summary>
    ///     Due deferred messages are returned to the given additional inbox work transport that matches their recipient,
    ///     else to the inbox's work transport.
    /// </summary>
    public DeferredMessageState(IInboxConfiguration inboxConfiguration, IEnumerable<ITransport> additionalInboxWorkTransports)
    {
        Guard.AgainstNull(inboxConfiguration);

        WorkTransport = Guard.AgainstNull(inboxConfiguration.WorkTransport);
        ErrorTransport = Guard.AgainstNull(inboxConfiguration.ErrorTransport);
        DeferredTransport = Guard.AgainstNull(inboxConfiguration.DeferredTransport);

        _additionalInboxWorkTransports = Guard.AgainstNull(additionalInboxWorkTransports).ToList();
    }

    public ITransport WorkTransport { get; }
    public ITransport? ErrorTransport { get; }
    public ITransport DeferredTransport { get; }
    public IReadOnlyList<ITransport> AdditionalInboxWorkTransports => _additionalInboxWorkTransports.AsReadOnly();
    public ReceivedMessage? ReceivedMessage { get; set; }
    public ITransport? ReceivedTransport { get; set; }
    public TransportMessage? TransportMessage { get; set; }

    /// <summary>
    ///     Whether the deferred message has been returned to its work transport.
    /// </summary>
    public bool DeferredMessageReturned { get; set; }

    public ITransport? FindAdditionalInboxWorkTransport(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out var candidate))
        {
            return null;
        }

        return _additionalInboxWorkTransports.Find(transport => transport.Uri.Uri.Equals(candidate));
    }
}
