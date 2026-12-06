using Shuttle.Contract;

namespace Shuttle.Hopper;

/// <summary>
///     The state of a middleware that applies the `IBusPolicy` to a received message that could not be processed, using
///     the failure settings of the processor.
/// </summary>
public abstract class MessageFailureState(ITransport workTransport, ITransport? errorTransport, ProcessorOptions processorOptions)
    : ReceivedMessageState(workTransport, errorTransport), IMessageFailureState
{
    public IReadOnlyList<TimeSpan> DurationToIgnoreOnFailure { get; } = (Guard.AgainstNull(processorOptions).IgnoreOnFailureDurations.Count > 0
        ? processorOptions.IgnoreOnFailureDurations
        : HopperOptions.DefaultIgnoreOnFailureDurations).ToList().AsReadOnly();

    public int MaximumFailureCount { get; } = processorOptions.MaximumFailureCount;
}
