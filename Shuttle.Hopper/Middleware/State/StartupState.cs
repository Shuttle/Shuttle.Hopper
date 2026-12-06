using Shuttle.Contract;
using Shuttle.Threading;

namespace Shuttle.Hopper;

/// <summary>
///     The state of the `StartupMiddleware`: the thread pools that are created, and started, while starting the bus.
/// </summary>
public class StartupState
{
    private readonly List<IProcessorThreadPool> _additionalInboxThreadPools = [];

    public IProcessorThreadPool? InboxThreadPool { get; private set; }
    public IReadOnlyList<IProcessorThreadPool> AdditionalInboxThreadPools => _additionalInboxThreadPools.AsReadOnly();
    public IProcessorThreadPool? OutboxThreadPool { get; private set; }
    public IProcessorThreadPool? DeferredMessageThreadPool { get; private set; }

    public void SetInboxThreadPool(IProcessorThreadPool threadPool)
    {
        InboxThreadPool = Guard.AgainstNull(threadPool);
    }

    public void AddAdditionalInboxThreadPool(IProcessorThreadPool threadPool)
    {
        _additionalInboxThreadPools.Add(Guard.AgainstNull(threadPool));
    }

    public void SetOutboxThreadPool(IProcessorThreadPool threadPool)
    {
        OutboxThreadPool = Guard.AgainstNull(threadPool);
    }

    public void SetDeferredMessageThreadPool(IProcessorThreadPool threadPool)
    {
        DeferredMessageThreadPool = Guard.AgainstNull(threadPool);
    }

    /// <summary>
    ///     Returns the thread pools in the order in which they are started: the inbox, the additional inboxes, the outbox
    ///     and then the deferred message processor.
    /// </summary>
    public IEnumerable<IProcessorThreadPool> GetThreadPoolsInStartOrder()
    {
        if (InboxThreadPool != null)
        {
            yield return InboxThreadPool;
        }

        foreach (var threadPool in _additionalInboxThreadPools)
        {
            yield return threadPool;
        }

        if (OutboxThreadPool != null)
        {
            yield return OutboxThreadPool;
        }

        if (DeferredMessageThreadPool != null)
        {
            yield return DeferredMessageThreadPool;
        }
    }

    /// <summary>
    ///     Returns the thread pools in the order in which they are disposed: the deferred message processor, the inbox, the
    ///     additional inboxes and then the outbox.
    /// </summary>
    public IEnumerable<IProcessorThreadPool> GetThreadPoolsInDisposeOrder()
    {
        if (DeferredMessageThreadPool != null)
        {
            yield return DeferredMessageThreadPool;
        }

        if (InboxThreadPool != null)
        {
            yield return InboxThreadPool;
        }

        foreach (var threadPool in _additionalInboxThreadPools)
        {
            yield return threadPool;
        }

        if (OutboxThreadPool != null)
        {
            yield return OutboxThreadPool;
        }
    }
}
