namespace Shuttle.Hopper;

/// <summary>
///     The capability of a middleware state that carries the `TransportMessage` that is being sent or received.  Transports
///     obtain the transport message of the current invocation through this interface (see
///     `MiddlewareContextExtensions.GetTransportMessage`).
/// </summary>
public interface ITransportMessageState
{
    TransportMessage? TransportMessage { get; set; }
}
