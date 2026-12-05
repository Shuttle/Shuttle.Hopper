using Shuttle.Contract;

namespace Shuttle.Hopper;

/// <summary>
///     The state of the `TransportMessageMiddleware`, which creates the `TransportMessage` for a message.
/// </summary>
public class TransportMessageState(object message, Action<TransportMessageBuilder>? transportMessageBuilder = null, TransportMessage? transportMessageReceived = null) : IMessageState
{
    public object? Message { get; set; } = Guard.AgainstNull(message);
    public Action<TransportMessageBuilder>? TransportMessageBuilder { get; } = transportMessageBuilder;

    /// <summary>
    ///     The transport message that is being handled when a message is sent from within a message handler.
    /// </summary>
    public TransportMessage? TransportMessageReceived { get; } = transportMessageReceived;

    public TransportMessage? TransportMessage { get; set; }
}
