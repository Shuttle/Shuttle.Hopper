using System.Diagnostics;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.OpenTelemetry;

public static class MiddlewareOptionsTelemetryExtensions
{
    private static readonly System.Reflection.Assembly HopperAssembly = typeof(Bus).Assembly;

    extension(MiddlewareOptions middlewareOptions)
    {
        /// <summary>
        ///     Wraps every invocation of a Hopper composite middleware (inbox, outbox, send, dispatch, deferred, startup,
        ///     shutdown, ...) in an Activity named after the composite middleware type.  Call once (see
        ///     `HopperBuilder.AddOpenTelemetry()`).
        /// </summary>
        public void AddOpenTelemetryTracing()
        {
            Guard.AgainstNull(middlewareOptions);

            middlewareOptions.MiddlewareStarting += (eventArgs, _) =>
            {
                if (!IsHopperInvocation(eventArgs))
                {
                    return Task.CompletedTask;
                }

                var activity = HopperTelemetry.ActivitySource.StartActivity(eventArgs.MiddlewareType.Name);

                if (activity != null)
                {
                    eventArgs.Context.Features.Set(new MiddlewareActivityFeature(activity));
                }

                return Task.CompletedTask;
            };

            middlewareOptions.MiddlewareCompleted += (eventArgs, _) =>
            {
                if (IsHopperInvocation(eventArgs))
                {
                    EndActivity(eventArgs.Context);
                }

                return Task.CompletedTask;
            };

            middlewareOptions.MiddlewareAborted += (eventArgs, _) =>
            {
                if (IsHopperInvocation(eventArgs))
                {
                    EndActivity(eventArgs.Context);
                }

                return Task.CompletedTask;
            };

            middlewareOptions.MiddlewareFailed += (eventArgs, _) =>
            {
                var activity = eventArgs.Context.Features.Get<MiddlewareActivityFeature>()?.Activity;

                // Raised for the middleware that threw and for each one that the exception passed through, so the
                // exception is recorded once; a failure middleware may still handle it, in which case the outermost
                // middleware is aborted rather than failed.
                if (activity != null && activity.Status != ActivityStatusCode.Error)
                {
                    activity.SetStatus(ActivityStatusCode.Error, eventArgs.Exception.Message);
                    activity.AddException(eventArgs.Exception);
                }

                if (IsHopperInvocation(eventArgs))
                {
                    EndActivity(eventArgs.Context);
                }

                return Task.CompletedTask;
            };
        }
    }

    /// <summary>
    ///     The outermost middleware is reported using its concrete type, which is also the context's `MiddlewareType`.
    /// </summary>
    private static bool IsHopperInvocation(MiddlewareEventArgs eventArgs)
    {
        return eventArgs.MiddlewareType == eventArgs.Context.MiddlewareType && eventArgs.MiddlewareType.Assembly == HopperAssembly;
    }

    private static void EndActivity(IMiddlewareContext context)
    {
        var activity = context.Features.Get<MiddlewareActivityFeature>()?.Activity;

        if (activity == null)
        {
            return;
        }

        context.Features.Set<MiddlewareActivityFeature>(null);

        activity.Dispose();
    }

    private sealed class MiddlewareActivityFeature(Activity activity)
    {
        public Activity Activity { get; } = activity;
    }
}
