using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.Testing;

/// <summary>
///     Records the date/time at which each message is received by the inbox, i.e. when the middleware that follows the
///     `IReceiveWorkMessageMiddleware` starts.
/// </summary>
public class InboxConcurrencyFeature : IDisposable
{
    private readonly List<DateTimeOffset> _datesAfterGetMessage = [];
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ILogger<InboxConcurrencyFeature> _logger;
    private readonly MiddlewareOptions _middlewareOptions;
    private DateTimeOffset _firstMessageReceivedDate = DateTimeOffset.MinValue;

    public InboxConcurrencyFeature(IOptions<MiddlewareOptions> middlewareOptions, ILogger<InboxConcurrencyFeature>? logger = null)
    {
        _logger = logger ?? NullLogger<InboxConcurrencyFeature>.Instance;
        _middlewareOptions = Guard.AgainstNull(Guard.AgainstNull(middlewareOptions).Value);

        _middlewareOptions.MiddlewareStarting += MiddlewareStarting;
    }

    public int OnAfterGetMessageCount => _datesAfterGetMessage.Count;

    public void Dispose()
    {
        _middlewareOptions.MiddlewareStarting -= MiddlewareStarting;
    }

    public bool AllMessagesReceivedWithinTimespan(TimeSpan expectedCompletionTimeSpan)
    {
        return _datesAfterGetMessage.All(dateTime => dateTime.Subtract(_firstMessageReceivedDate) <= expectedCompletionTimeSpan);
    }

    private async Task MiddlewareStarting(MiddlewareEventArgs eventArgs, CancellationToken cancellationToken)
    {
        if (eventArgs.Context.MiddlewareType != typeof(InboxMessageMiddleware) || eventArgs.MiddlewareType != typeof(IDeserializeTransportMessageMiddleware))
        {
            return;
        }

        await _lock.WaitAsync(cancellationToken);

        try
        {
            var dateTime = DateTimeOffset.UtcNow;

            if (_firstMessageReceivedDate == DateTimeOffset.MinValue)
            {
                _firstMessageReceivedDate = DateTimeOffset.UtcNow;

                _logger.LogInformation("Offset date: {0:yyyy-MM-dd HH:mm:ss.fff}", _firstMessageReceivedDate);
            }

            _datesAfterGetMessage.Add(dateTime);

            _logger.LogInformation("Dequeued date: {0:yyyy-MM-dd HH:mm:ss.fff}", dateTime);
        }
        finally
        {
            _lock.Release();
        }
    }
}
