using Microsoft.Extensions.DependencyInjection;
using Shuttle.Contract;
using Shuttle.Threading;

namespace Shuttle.Hopper;

public class BusControl(IServiceScopeFactory serviceScopeFactory) : IBusControl
{
    private CancellationTokenSource _cancellationTokenSource = new();

    private List<IProcessorThreadPool> _additionalInboxThreadPools = [];
    private IProcessorThreadPool? _deferredMessageThreadPool;

    private bool _disposed;
    private IProcessorThreadPool? _inboxThreadPool;
    private IProcessorThreadPool? _outboxThreadPool;

    public async Task<IBusControl> StartAsync(CancellationToken cancellationToken = default)
    {
        if (Started)
        {
            throw new ApplicationException(Resources.BusInstanceAlreadyStarted);
        }

        _cancellationTokenSource = new();

        using var serviceScope = Guard.AgainstNull(serviceScopeFactory).CreateScope();

        var startupMiddleware = serviceScope.ServiceProvider.GetRequiredService<IStartupMiddleware>();
        var startupState = new StartupState();

        Started = true; // required for using Bus in OnStarted event

        try
        {
            await startupMiddleware.InvokeAsync(startupState, _cancellationTokenSource.Token).ConfigureAwait(false);

            SetThreadPools(startupState);

            var busConfiguration = serviceScope.ServiceProvider.GetRequiredService<IBusConfiguration>();

            Inbox = busConfiguration.Inbox;
            Outbox = busConfiguration.Outbox;
        }
        catch
        {
            // The thread pools that were started before the failure would otherwise keep processing.
            await _cancellationTokenSource.CancelAsync();

            SetThreadPools(startupState);
            DisposeThreadPools();

            Started = false;

            throw;
        }

        return this;
    }

    private void SetThreadPools(StartupState state)
    {
        _inboxThreadPool = state.InboxThreadPool;
        _additionalInboxThreadPools = state.AdditionalInboxThreadPools;
        _outboxThreadPool = state.OutboxThreadPool;
        _deferredMessageThreadPool = state.DeferredMessageThreadPool;
    }

    private void DisposeThreadPools()
    {
        _deferredMessageThreadPool?.Dispose();
        _inboxThreadPool?.Dispose();

        foreach (var threadPool in _additionalInboxThreadPools)
        {
            threadPool.Dispose();
        }

        _outboxThreadPool?.Dispose();

        _deferredMessageThreadPool = null;
        _inboxThreadPool = null;
        _additionalInboxThreadPools = [];
        _outboxThreadPool = null;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return;
        }

        await _cancellationTokenSource.CancelAsync();

        DisposeThreadPools();

        try
        {
            using var serviceScope = Guard.AgainstNull(serviceScopeFactory).CreateScope();

            var shutdownMiddleware = serviceScope.ServiceProvider.GetRequiredService<IShutdownMiddleware>();

            await shutdownMiddleware.InvokeAsync(new(), CancellationToken.None).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // ignore
        }

        Inbox = null;
        Outbox = null;

        Started = false;
    }

    public bool Started { get; private set; }

    public IInboxConfiguration? Inbox
    {
        get => Started ? field : throw new ApplicationException(Resources.BusInstanceNotStarted);
        private set;
    }

    public IOutboxConfiguration? Outbox
    {
        get => Started ? field : throw new ApplicationException(Resources.BusInstanceNotStarted);
        private set;
    }

    public void Dispose()
    {
        DisposeAsync().GetAwaiter().GetResult();
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        await StopAsync().ConfigureAwait(false);

        _disposed = true;
    }
}