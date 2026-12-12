using System.Diagnostics;
using Shuttle.Contract;

namespace Shuttle.Hopper.OpenTelemetry;

/// <summary>
///     The activity of the composite middleware that is being invoked, kept in the middleware context's features so that
///     a failure reported through `MiddlewareOptions.MiddlewareFailed` can be recorded against it, also when a failure
///     middleware then handles the exception.
/// </summary>
public sealed class CompositeActivityFeature(Activity activity)
{
    public Activity Activity { get; } = Guard.AgainstNull(activity);

    /// <summary>
    ///     Marks the activity as failed and records the exception, unless a failure has already been recorded; an exception
    ///     is reported for the middleware that threw it and for each middleware that it passes through.
    /// </summary>
    public static void RecordException(Activity activity, Exception exception)
    {
        Guard.AgainstNull(activity);
        Guard.AgainstNull(exception);

        if (activity.Status == ActivityStatusCode.Error)
        {
            return;
        }

        activity.SetStatus(ActivityStatusCode.Error, exception.Message);
        activity.AddException(exception);
    }
}
