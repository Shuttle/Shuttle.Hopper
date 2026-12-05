using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public class DefaultBusPolicy : IBusPolicy
{
    public MessageFailureAction EvaluateMessageHandlingFailure(IMiddlewareContext<IMessageFailureState> context, Exception exception)
    {
        return DefaultEvaluation(context);
    }

    public MessageFailureAction EvaluateOutboxFailure(IMiddlewareContext<IMessageFailureState> context, Exception exception)
    {
        return DefaultEvaluation(context);
    }

    private static MessageFailureAction DefaultEvaluation(IMiddlewareContext<IMessageFailureState> context)
    {
        var state = Guard.AgainstNull(context).State;
        var transportMessage = Guard.AgainstNull(state.TransportMessage);
        var durationToIgnoreOnFailure = Guard.AgainstNull(state.DurationToIgnoreOnFailure);

        TimeSpan timeSpanToIgnoreRetriedMessage;

        var failureIndex = transportMessage.FailureMessages.Count + 1;
        var retry = failureIndex < state.MaximumFailureCount;

        if (!retry || durationToIgnoreOnFailure.Count == 0)
        {
            timeSpanToIgnoreRetriedMessage = TimeSpan.Zero;
        }
        else
        {
            timeSpanToIgnoreRetriedMessage = durationToIgnoreOnFailure.Count < failureIndex
                ? durationToIgnoreOnFailure[^1]
                : durationToIgnoreOnFailure[failureIndex - 1];
        }

        return new(retry, timeSpanToIgnoreRetriedMessage);
    }
}
