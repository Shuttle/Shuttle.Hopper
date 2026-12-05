namespace Shuttle.Hopper;

/// <summary>
///     The capability of a middleware state that applies the `IBusPolicy` to a received message that could not be processed.
/// </summary>
public interface IMessageFailureState : IReceivedMessageState
{
    IReadOnlyList<TimeSpan> DurationToIgnoreOnFailure { get; }
    int MaximumFailureCount { get; }
}
