using Shuttle.Contract;

namespace Shuttle.Hopper;

/// <summary>
///     The state of a middleware that receives a message from a transport and deserializes its `TransportMessage`.
/// </summary>
public abstract class ReceivedMessageState(ITransport workTransport, ITransport? errorTransport) : IReceivedMessageState
{
    public ITransport WorkTransport { get; } = Guard.AgainstNull(workTransport);
    public ITransport? ErrorTransport { get; } = errorTransport;
    public ReceivedMessage? ReceivedMessage { get; private set; }
    public ITransport? ReceivedTransport { get; private set; }
    public TransportMessage? TransportMessage { get; private set; }

    /// <summary>
    ///     Records the message that was received, along with the transport that it was received from.
    /// </summary>
    public void MessageReceived(ReceivedMessage receivedMessage, ITransport transport)
    {
        ReceivedMessage = Guard.AgainstNull(receivedMessage);
        ReceivedTransport = Guard.AgainstNull(transport);
    }

    /// <summary>
    ///     Records the `TransportMessage` that was deserialized from the `ReceivedMessage`.
    /// </summary>
    public void TransportMessageDeserialized(TransportMessage transportMessage)
    {
        TransportMessage = Guard.AgainstNull(transportMessage);
    }

    /// <summary>
    ///     Clears the received message and its `TransportMessage`, as though nothing had been received.
    /// </summary>
    protected void ClearReceivedMessage()
    {
        ReceivedMessage = null;
        TransportMessage = null;
    }
}
