using Shuttle.Contract;

namespace Shuttle.Hopper;

public class OutboxState : IMessageFailureState
{
    public OutboxState(IOutboxConfiguration outboxConfiguration, ProcessorOptions outboxOptions)
    {
        Guard.AgainstNull(outboxConfiguration);
        Guard.AgainstNull(outboxOptions);

        WorkTransport = Guard.AgainstNull(outboxConfiguration.WorkTransport);
        ErrorTransport = outboxConfiguration.ErrorTransport;
        DurationToIgnoreOnFailure = (outboxOptions.IgnoreOnFailureDurations.Count > 0
            ? outboxOptions.IgnoreOnFailureDurations
            : HopperOptions.DefaultIgnoreOnFailureDurations).ToList().AsReadOnly();
        MaximumFailureCount = outboxOptions.MaximumFailureCount;
    }

    public ITransport WorkTransport { get; }
    public ITransport? ErrorTransport { get; }
    public IReadOnlyList<TimeSpan> DurationToIgnoreOnFailure { get; }
    public int MaximumFailureCount { get; }
    public ReceivedMessage? ReceivedMessage { get; set; }
    public ITransport? ReceivedTransport { get; set; }
    public TransportMessage? TransportMessage { get; set; }
}
