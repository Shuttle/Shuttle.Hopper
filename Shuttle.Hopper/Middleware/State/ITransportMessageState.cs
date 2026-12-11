namespace Shuttle.Hopper;

/// <summary>
///     The capability of a middleware state that carries the `TransportMessage` that is being sent or received.  Transports
///     obtain the transport message of the current invocation through this interface (see
///     `MiddlewareContextExtensions.GetTransportMessage`).
/// </summary>
/// <remarks>
///     The state interfaces are read-only since they are also exposed to transports, event handlers and message handlers
///     (`IHandlerContext.MiddlewareContext`); only the middleware that produces a value sets it, through the concrete state class.
/// </remarks>
public interface ITransportMessageState
{
    TransportMessage? TransportMessage { get; }
}
