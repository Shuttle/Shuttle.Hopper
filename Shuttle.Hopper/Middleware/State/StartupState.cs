using Shuttle.Threading;

namespace Shuttle.Hopper;

/// <summary>
///     The state of the `StartupMiddleware`: the thread pools that are created, and started, while starting the bus.
/// </summary>
public class StartupState
{
    public IProcessorThreadPool? InboxThreadPool { get; set; }
    public List<IProcessorThreadPool> AdditionalInboxThreadPools { get; set; } = [];
    public IProcessorThreadPool? OutboxThreadPool { get; set; }
    public IProcessorThreadPool? DeferredMessageThreadPool { get; set; }
}
