using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Threading;

namespace Shuttle.Hopper;

public interface IConfigureThreadPoolsMiddleware : IMiddleware<StartupState>;

/// <summary>
///     Creates the processor thread pools of the inboxes, the outbox and the deferred message processors.
/// </summary>
public class ConfigureThreadPoolsMiddleware(IOptions<HopperOptions> hopperOptions, IOptions<ThreadingOptions> threadingOptions, IServiceScopeFactory serviceScopeFactory, IBusConfiguration busConfiguration, IProcessorIdleStrategy processorIdleStrategy)
    : IConfigureThreadPoolsMiddleware
{
    private readonly IBusConfiguration _busConfiguration = Guard.AgainstNull(busConfiguration);
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);
    private readonly IProcessorIdleStrategy _processorIdleStrategy = Guard.AgainstNull(processorIdleStrategy);
    private readonly IServiceScopeFactory _serviceScopeFactory = Guard.AgainstNull(serviceScopeFactory);
    private readonly ThreadingOptions _threadingOptions = Guard.AgainstNull(Guard.AgainstNull(threadingOptions).Value);

    public async Task InvokeAsync(IMiddlewareContext<StartupState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var state = Guard.AgainstNull(context).State;

        if (_busConfiguration.HasInbox() && _busConfiguration.Inbox!.HasDeferredTransport())
        {
            // A pool of one so that the deferred message thread shares the lifecycle handling that `BusControl`
            // applies to the other thread pools; a bare `ProcessorThread` is never stopped.
            state.SetDeferredMessageThreadPool(CreateThreadPool("DeferredMessageProcessor", 1));
        }

        if (_busConfiguration.HasInbox())
        {
            state.SetInboxThreadPool(CreateThreadPool("InboxProcessor", _hopperOptions.Inbox.ThreadCount));

            foreach (var name in _busConfiguration.AdditionalInboxes.Keys)
            {
                state.AddAdditionalInboxThreadPool(CreateThreadPool(InboxProcessor.GetServiceKey(name), _hopperOptions.AdditionalInboxes[name].ThreadCount));
            }

            foreach (var name in _busConfiguration.AdditionalInboxes.Keys.Where(name => _hopperOptions.AdditionalInboxes[name].DeferredTransportUri != null))
            {
                state.AddAdditionalInboxThreadPool(CreateThreadPool(DeferredMessageProcessor.GetServiceKey(name), 1));
            }
        }

        if (_busConfiguration.HasOutbox())
        {
            state.SetOutboxThreadPool(CreateThreadPool("OutboxProcessor", _hopperOptions.Outbox.ThreadCount));
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }

    private IProcessorThreadPool CreateThreadPool(string name, int threadCount)
    {
        return new ProcessorThreadPool(name, threadCount, _serviceScopeFactory, _threadingOptions, _processorIdleStrategy);
    }
}
