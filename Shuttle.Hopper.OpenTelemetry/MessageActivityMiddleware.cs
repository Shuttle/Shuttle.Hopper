using System.Diagnostics;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.OpenTelemetry;

public interface IMessageActivityMiddleware : IMiddleware<ITransportMessageState>;

/// <summary>
///     Receive side: inserted before the `IHandleMessageMiddleware`.  The `TransportMessage` and the deserialized message
///     are both available, so the trace context that was stamped on the way in is extracted and a child span is started
///     for handling the message; the span is current for the message handler, and everything after it.
/// </summary>
public class MessageActivityMiddleware : IMessageActivityMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<ITransportMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(next);

        var transportMessage = Guard.AgainstNull(context).State.TransportMessage;

        if (transportMessage == null)
        {
            await next(cancellationToken).ConfigureAwait(false);

            return;
        }

        var parentContext = TraceContext.ExtractContext(transportMessage.Headers);
        var activityName = string.IsNullOrEmpty(transportMessage.MessageType) ? "HandleMessage" : transportMessage.MessageType;

        using var activity = HopperTelemetry.ActivitySource.StartActivity(activityName, ActivityKind.Consumer, parentContext);

        if (activity != null)
        {
            TraceContext.ExtractBaggage(transportMessage.Headers, activity);

            if (!string.IsNullOrEmpty(transportMessage.CorrelationId))
            {
                activity.SetTag("hopper.message.correlation_id", transportMessage.CorrelationId);
            }

            activity.SetTag("hopper.message.id", transportMessage.MessageId.ToString());
            activity.SetTag("hopper.message.type", transportMessage.MessageType);
        }

        try
        {
            await next(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (activity != null)
        {
            activity.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity.AddException(ex);

            throw;
        }
    }
}
