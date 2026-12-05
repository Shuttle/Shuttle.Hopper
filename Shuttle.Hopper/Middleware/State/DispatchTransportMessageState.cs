using Shuttle.Contract;

namespace Shuttle.Hopper;

/// <summary>
///     The state of the `DispatchTransportMessageMiddleware`, which sends a `TransportMessage` to its recipient.
/// </summary>
public class DispatchTransportMessageState(TransportMessage transportMessage, TransportMessage? transportMessageReceived = null) : ITransportMessageState
{
    public TransportMessage? TransportMessage { get; set; } = Guard.AgainstNull(transportMessage);

    /// <summary>
    ///     The transport message that is being handled when a message is sent from within a message handler.
    /// </summary>
    public TransportMessage? TransportMessageReceived { get; } = transportMessageReceived;

    public Stream? TransportMessageStream { get; set; }
}
