using Shuttle.Contract;

namespace Shuttle.Hopper;

public class InboxMessageState : IInboxMessageState
{
    public InboxMessageState(IInboxConfiguration inboxConfiguration, ProcessorOptions processorOptions, IDeferredMessageProcessorContext? deferredMessageProcessorContext = null)
    {
        Guard.AgainstNull(inboxConfiguration);
        Guard.AgainstNull(processorOptions);

        WorkTransport = Guard.AgainstNull(inboxConfiguration.WorkTransport);
        DeferredTransport = inboxConfiguration.DeferredTransport;
        ErrorTransport = inboxConfiguration.ErrorTransport;
        DurationToIgnoreOnFailure = (processorOptions.IgnoreOnFailureDurations.Count > 0
            ? processorOptions.IgnoreOnFailureDurations
            : HopperOptions.DefaultIgnoreOnFailureDurations).ToList().AsReadOnly();
        MaximumFailureCount = processorOptions.MaximumFailureCount;
        DeferredMessageProcessorContext = deferredMessageProcessorContext;
    }

    public ITransport WorkTransport { get; }
    public ITransport? ErrorTransport { get; }
    public ITransport? DeferredTransport { get; }
    public IDeferredMessageProcessorContext? DeferredMessageProcessorContext { get; }
    public IReadOnlyList<TimeSpan> DurationToIgnoreOnFailure { get; }
    public int MaximumFailureCount { get; }
    public ReceivedMessage? ReceivedMessage { get; set; }
    public ITransport? ReceivedTransport { get; set; }
    public TransportMessage? TransportMessage { get; set; }
    public object? Message { get; set; }
    public bool MessageHandlerInvoked { get; set; }
    public object? HandlerContext { get; set; }
}
