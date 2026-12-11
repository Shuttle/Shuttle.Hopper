using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.Testing;

/// <summary>
///     Counts the messages that the inbox has handled (the `IAcknowledgeMessageMiddleware` starts) and the deferred messages
///     that have been returned to the inbox (the `IProcessDeferredMessageMiddleware` completes).
/// </summary>
public class DeferredMessageFeature : IDisposable
{
    private readonly int _deferredMessageCount;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ILogger<DeferredMessageFeature> _logger;
    private readonly MiddlewareOptions _middlewareOptions;

    public DeferredMessageFeature(IOptions<MessageCountOptions> messageCountOptions, IOptions<MiddlewareOptions> middlewareOptions, ILogger<DeferredMessageFeature>? logger = null)
    {
        _deferredMessageCount = Guard.AgainstNull(Guard.AgainstNull(messageCountOptions).Value).MessageCount;
        _middlewareOptions = Guard.AgainstNull(Guard.AgainstNull(middlewareOptions).Value);
        _logger = logger ?? NullLogger<DeferredMessageFeature>.Instance;

        _middlewareOptions.MiddlewareStarting += MiddlewareStarting;
        _middlewareOptions.MiddlewareCompleted += MiddlewareCompleted;
    }

    public int NumberOfDeferredMessagesReturned { get; private set; }
    public int NumberOfMessagesHandled { get; private set; }

    public void Dispose()
    {
        _middlewareOptions.MiddlewareStarting -= MiddlewareStarting;
        _middlewareOptions.MiddlewareCompleted -= MiddlewareCompleted;
    }

    public async ValueTask<bool> HasPendingDeferredMessagesAsync()
    {
        await _lock.WaitAsync();

        try
        {
            return NumberOfMessagesHandled < _deferredMessageCount;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task MiddlewareStarting(MiddlewareEventArgs eventArgs, CancellationToken cancellationToken)
    {
        if (eventArgs.Context.MiddlewareType != typeof(InboxMessageMiddleware) || eventArgs.MiddlewareType != typeof(IAcknowledgeMessageMiddleware))
        {
            return;
        }

        _logger.LogInformation("[MessageHandled]");

        await _lock.WaitAsync(cancellationToken);

        try
        {
            NumberOfMessagesHandled++;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task MiddlewareCompleted(MiddlewareEventArgs eventArgs, CancellationToken cancellationToken)
    {
        if (eventArgs.MiddlewareType != typeof(IProcessDeferredMessageMiddleware) || eventArgs.Context.State is not DeferredMessageState state)
        {
            return;
        }

        var hasDeferredMessageReturned = state.DeferredMessageReturned;

        _logger.LogInformation($"[DeferredMessageProcessed] : deferred message returned = '{hasDeferredMessageReturned}'");

        if (!hasDeferredMessageReturned)
        {
            return;
        }

        await _lock.WaitAsync(cancellationToken);

        try
        {
            NumberOfDeferredMessagesReturned++;
        }
        finally
        {
            _lock.Release();
        }
    }
}
