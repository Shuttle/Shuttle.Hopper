using Shuttle.Contract;

namespace Shuttle.Hopper;

public class InboxMessageState(IInboxConfiguration inboxConfiguration, ProcessorOptions processorOptions, IDeferredMessageProcessorContext? deferredMessageProcessorContext = null)
    : MessageFailureState(Guard.AgainstNull(Guard.AgainstNull(inboxConfiguration).WorkTransport), inboxConfiguration.ErrorTransport, processorOptions), IInboxMessageState
{
    public ITransport? DeferredTransport { get; } = inboxConfiguration.DeferredTransport;
    public IDeferredMessageProcessorContext? DeferredMessageProcessorContext { get; } = deferredMessageProcessorContext;
    public object? Message { get; private set; }
    public bool MessageHandlerInvoked { get; private set; }

    /// <summary>
    ///     Records the message that was deserialized from the `TransportMessage`.
    /// </summary>
    public void MessageDeserialized(object message)
    {
        Message = Guard.AgainstNull(message);
    }

    /// <summary>
    ///     Records whether a message handler was invoked for the `Message`.
    /// </summary>
    public void MessageHandlerInvocationCompleted(bool messageHandlerInvoked)
    {
        MessageHandlerInvoked = messageHandlerInvoked;
    }
}
