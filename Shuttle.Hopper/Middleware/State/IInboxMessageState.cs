namespace Shuttle.Hopper;

/// <summary>
///     The capability of a middleware state that handles a message received on an inbox.
/// </summary>
public interface IInboxMessageState : IMessageState, IMessageFailureState
{
    ITransport? DeferredTransport { get; }

    /// <summary>
    ///     The deferred message processor context that is notified when a message is deferred.
    /// </summary>
    IDeferredMessageProcessorContext? DeferredMessageProcessorContext { get; }

    bool MessageHandlerInvoked { get; set; }

    /// <summary>
    ///     The `IHandlerContext{T}` that was passed to the message handler, if any.
    /// </summary>
    object? HandlerContext { get; set; }
}
