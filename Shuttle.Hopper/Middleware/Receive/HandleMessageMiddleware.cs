using System.Reflection;
using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Reflection;
using Shuttle.Serialization;

namespace Shuttle.Hopper;

public interface IHandleMessageMiddleware : IMiddleware<InboxMessageState>;

public class HandleMessageMiddleware(IOptions<HopperOptions> hopperOptions, IMessageHandlerInvoker messageHandlerInvoker, ISerializer serializer)
    : IHandleMessageMiddleware
{
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);
    private readonly IMessageHandlerInvoker _messageHandlerInvoker = Guard.AgainstNull(messageHandlerInvoker);
    private readonly ISerializer _serializer = Guard.AgainstNull(serializer);

    public async Task InvokeAsync(IMiddlewareContext<InboxMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;
        var transportMessage = Guard.AgainstNull(state.TransportMessage);

        if (!transportMessage.HasExpired())
        {
            await HandleAsync(context, transportMessage, cancellationToken).ConfigureAwait(false);
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleAsync(IMiddlewareContext<InboxMessageState> context, TransportMessage transportMessage, CancellationToken cancellationToken)
    {
        var state = context.State;
        var message = Guard.AgainstNull(state.Message);
        var errorTransport = state.ErrorTransport;

        try
        {
            var messageHandlerInvoked = await _messageHandlerInvoker.InvokeAsync(context, cancellationToken).ConfigureAwait(false);

            state.MessageHandlerInvocationCompleted(messageHandlerInvoked);

            if (messageHandlerInvoked)
            {
                return;
            }

            await _hopperOptions.MessageNotHandled.InvokeAsync(new(state.WorkTransport, context, transportMessage, message), cancellationToken);

            if (_hopperOptions.RemoveMessagesNotHandled)
            {
                return;
            }

            if (errorTransport == null)
            {
                throw new InvalidOperationException(string.Format(Resources.MessageNotHandledMissingErrorTransportFailure, message.GetType().FullName, transportMessage.MessageId));
            }

            transportMessage.RegisterFailure(string.Format(Resources.MessageNotHandledFailure, message.GetType().FullName, transportMessage.MessageId, errorTransport.Uri));

            await using var stream = await _serializer.SerializeAsync(transportMessage, cancellationToken).ConfigureAwait(false);

            await errorTransport.SendAsync(stream, context, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            var exception = ex.TrimLeading<TargetInvocationException>();

            await _hopperOptions.HandlerException.InvokeAsync(new(transportMessage, message, exception, context), cancellationToken);

            if (ReferenceEquals(exception, ex))
            {
                throw;
            }

            throw exception;
        }
    }
}
