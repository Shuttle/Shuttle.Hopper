using System.Diagnostics;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.OpenTelemetry;

/// <summary>
///     Inserted as the first middleware of a Hopper composite middleware (see `HopperBuilder.AddOpenTelemetry()`): wraps
///     the invocation of the rest of the chain in an `Activity` named after the composite middleware.  Since the activity is
///     started from within the chain (rather than from a `MiddlewareOptions` event handler, whose changes to the ambient
///     context do not flow back to the caller), it is `Activity.Current` for every middleware that follows.  As a result,
///     the trace context that the `TraceContextMiddleware` writes to an outgoing message is that of the
///     `TransportMessageMiddleware` activity, which is therefore the parent of the receiving side's message activity.
/// </summary>
/// <param name="name">The name of the activity: the composite middleware's type name.</param>
/// <param name="kind">The kind of the activity.</param>
/// <param name="parentFromTransportMessage">
///     When `true`, the activity is parented to the trace context in the headers of the state's `TransportMessage`, if
///     there is one.  Used for the `DispatchTransportMessageMiddleware`, which is invoked after the
///     `TransportMessageMiddleware` has completed (and once per subscriber when publishing, or later on by the outbox), so
///     that every dispatch is part of the trace of the message that it sends.  The ambient activity, if it belongs to
///     another trace, is added as a link.
/// </param>
public class CompositeActivityMiddleware(string name, ActivityKind kind = ActivityKind.Internal, bool parentFromTransportMessage = false) : IMiddleware<object>
{
    private readonly string _name = Guard.AgainstEmpty(name);

    public async Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(context);
        Guard.AgainstNull(next);

        using var activity = StartActivity(context.State);

        if (activity == null)
        {
            await next(cancellationToken).ConfigureAwait(false);

            return;
        }

        var features = context.Features;
        var previous = features.Get<CompositeActivityFeature>();

        features.Set(new CompositeActivityFeature(activity));

        try
        {
            await next(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            CompositeActivityFeature.RecordException(activity, ex);

            throw;
        }
        finally
        {
            SetMessageTags(activity, context.State);

            features.Set(previous);
        }
    }

    private Activity? StartActivity(object state)
    {
        if (!parentFromTransportMessage || state is not ITransportMessageState { TransportMessage: { } transportMessage })
        {
            return HopperTelemetry.ActivitySource.StartActivity(_name, kind);
        }

        var parentContext = TraceContext.ExtractContext(transportMessage.Headers);

        if (parentContext == default)
        {
            return HopperTelemetry.ActivitySource.StartActivity(_name, kind);
        }

        var current = Activity.Current;

        var links = current != null && current.TraceId != parentContext.TraceId
            ? new[] { new ActivityLink(current.Context) }
            : null;

        return HopperTelemetry.ActivitySource.StartActivity(_name, kind, parentContext, links: links);
    }

    private static void SetMessageTags(Activity activity, object state)
    {
        if (state is not ITransportMessageState { TransportMessage: { } transportMessage })
        {
            return;
        }

        activity.SetTag("hopper.message.id", transportMessage.MessageId.ToString());
        activity.SetTag("hopper.message.type", transportMessage.MessageType);

        if (!string.IsNullOrEmpty(transportMessage.CorrelationId))
        {
            activity.SetTag("hopper.message.correlation_id", transportMessage.CorrelationId);
        }

        if (!string.IsNullOrEmpty(transportMessage.RecipientInboxWorkTransportUri))
        {
            activity.SetTag("hopper.message.recipient", transportMessage.RecipientInboxWorkTransportUri);
        }
    }
}
