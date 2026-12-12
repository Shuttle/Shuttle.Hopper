using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.OpenTelemetry;

public static class MiddlewareOptionsTelemetryExtensions
{
    extension(MiddlewareOptions middlewareOptions)
    {
        /// <summary>
        ///     Records a failure of any middleware against the activity of the Hopper composite middleware that is being
        ///     invoked (see `CompositeActivityMiddleware`), also when a failure middleware then handles the exception.  The
        ///     activities themselves are started by the `CompositeActivityMiddleware` that `HopperBuilder.AddOpenTelemetry()`
        ///     inserts into each Hopper composite middleware.  Call once (see `HopperBuilder.AddOpenTelemetry()`).
        /// </summary>
        public void AddOpenTelemetryTracing()
        {
            Guard.AgainstNull(middlewareOptions);

            middlewareOptions.MiddlewareFailed += (eventArgs, _) =>
            {
                var activity = eventArgs.Context.Features.Get<CompositeActivityFeature>()?.Activity;

                if (activity != null)
                {
                    CompositeActivityFeature.RecordException(activity, eventArgs.Exception);
                }

                return Task.CompletedTask;
            };
        }
    }
}
