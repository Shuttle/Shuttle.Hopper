using System.Transactions;
using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Reflection;
using Shuttle.Serialization;

namespace Shuttle.Hopper;

public interface IReceiveFailureMiddleware : IMiddleware<IMessageFailureState>;

/// <summary>
///     The outermost middleware of the inbox: handles any exception raised by the middleware that follow it by applying
///     the `IBusPolicy`, i.e. the message is retried, moved to the error transport, or released, and the invocation is
///     aborted.
/// </summary>
public class ReceiveFailureMiddleware(IBusPolicy policy, ISerializer serializer) : IReceiveFailureMiddleware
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
        using var tx = new TransactionScope(TransactionScopeOption.RequiresNew, TransactionScopeAsyncFlowOption.Enabled);

        var state = context.State;
        var transportMessage = state.TransportMessage;
        var receivedMessage = state.ReceivedMessage;
        var workTransport = Guard.AgainstNull(state.WorkTransport);

        if (receivedMessage == null)
        {
            tx.Complete();

            return;
        }

        if (transportMessage == null)
        {
            await workTransport.ReleaseAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);

            tx.Complete();

            return;
        }

        var action = _policy.EvaluateMessageHandlingFailure(context, exception);
        var errorTransport = state.ErrorTransport;

        transportMessage.RegisterFailure(exception.AllMessages(), action.TimeSpanToIgnoreRetriedMessage);

        var retry = workTransport.Type == TransportType.Queue
                    && !exception.Contains<UnrecoverableHandlerException>()
                    && action.Retry;

        var poison = errorTransport != null && !retry;

        if (retry || poison)
        {
            await using (var stream = await _serializer.SerializeAsync(transportMessage, cancellationToken).ConfigureAwait(false))
            {
                if (retry)
                {
                    await workTransport.SendAsync(stream, context, cancellationToken).ConfigureAwait(false);
                }

                if (poison)
                {
                    await errorTransport!.SendAsync(stream, context, cancellationToken).ConfigureAwait(false);
                }
            }

            await workTransport.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await workTransport.ReleaseAsync(receivedMessage.AcknowledgementToken, context, cancellationToken).ConfigureAwait(false);
        }

        tx.Complete();
    }
}
