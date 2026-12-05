using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IBusPolicy
{
    MessageFailureAction EvaluateMessageHandlingFailure(IMiddlewareContext<IMessageFailureState> context, Exception exception);
    MessageFailureAction EvaluateOutboxFailure(IMiddlewareContext<IMessageFailureState> context, Exception exception);
}
