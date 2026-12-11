using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Reflection;
using Shuttle.Serialization;

namespace Shuttle.Hopper;

public interface IOutboxFailureMiddleware : IMiddleware<IMessageFailureState>;

/// <summary>
///     The outermost middleware of the outbox: handles any exception raised by the middleware that follow it by applying
///     the `IBusPolicy`, i.e. the message is retried, moved to the error transport, or released, and the invocation is
///     aborted.
/// </summary>
public class OutboxFailureMiddleware(IBusPolicy policy, ISerializer serializer) : IOutboxFailureMiddleware
{
    private readonly IBusPolicy _policy = Guard.AgainstNull(policy);
    private readonly ISerializer _serializer = Guard.AgainstNull(serializer);

    public async Task InvokeAsync(IMiddlewareContext<IMessageFailureState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(context);

        try
        {
            await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            try
            {
                await HandleAsync(context, ex, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                context.Abort();
            }
        }
    }

    private async Task HandleAsync(IMiddlewareContext<IMessageFailureState> context, Exception exception, CancellationToken cancellationToken)
    {
        var state = context.State;
        var receivedMessage = state.ReceivedMessage;
        var transportMessage = state.TransportMessage;
        var workTransport = Guard.AgainstNull(state.WorkTransport);
        var errorTransport = state.ErrorTransport;

        if (receivedMessage == null)
        {
            return;
        }

        if (transportMessage == null || workTransport.Type != TransportType.Queue)
        {
            await workTransport.ReleaseAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);

            return;
        }

        var action = _policy.EvaluateOutboxFailure(context, exception);

        transportMessage.RegisterFailure(exception.AllMessages(), action.TimeSpanToIgnoreRetriedMessage);

        await using (var stream = await _serializer.SerializeAsync(transportMessage, cancellationToken).ConfigureAwait(false))
        {
            await (action.Retry || errorTransport == null ? workTransport : errorTransport).SendAsync(stream, context, cancellationToken).ConfigureAwait(false);
        }

        await workTransport.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);
    }
}
