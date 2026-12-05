namespace Shuttle.Hopper;

/// <summary>
///     The capability of a middleware state that receives a message from a transport.
/// </summary>
public interface IReceivedMessageState : ITransportMessageState
{
    ITransport WorkTransport { get; }
    ITransport? ErrorTransport { get; }
    ReceivedMessage? ReceivedMessage { get; set; }

    /// <summary>
    ///     The transport that the `ReceivedMessage` was taken from.  The inbox middleware receives from the work transport
    ///     whereas the deferred message middleware receives from the deferred transport, so middleware that is shared between
    ///     the two may not assume the work transport.
    /// </summary>
    ITransport? ReceivedTransport { get; set; }
}
