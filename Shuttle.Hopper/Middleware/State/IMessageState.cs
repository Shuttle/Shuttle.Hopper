namespace Shuttle.Hopper;

/// <summary>
///     The capability of a middleware state that carries the message that is wrapped by the `TransportMessage`.
/// </summary>
public interface IMessageState : ITransportMessageState
{
    object? Message { get; set; }
}
