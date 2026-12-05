using Shuttle.Contract;
using Shuttle.Threading;

namespace Shuttle.Hopper;

/// <param name="createState">Creates the state of each invocation, which binds the inbox whose deferred transport is processed.</param>
public class DeferredMessageProcessor(IDeferredMessageMiddleware deferredMessageMiddleware, IDeferredMessageProcessorContext deferredMessageProcessorContext, Func<DeferredMessageState> createState)
    : IProcessor
{
    private readonly Func<DeferredMessageState> _createState = Guard.AgainstNull(createState);
    private readonly IDeferredMessageMiddleware _deferredMessageMiddleware = Guard.AgainstNull(deferredMessageMiddleware);
    private readonly IDeferredMessageProcessorContext _deferredMessageProcessorContext = Guard.AgainstNull(deferredMessageProcessorContext);

    public static string GetServiceKey(string inboxName)
    {
        return $"DeferredMessageProcessor:{Guard.AgainstEmpty(inboxName).ToLowerInvariant()}";
    }

    public async ValueTask<bool> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!_deferredMessageProcessorContext.ShouldCheckDeferredMessages)
        {
            return false;
        }

        var state = _createState();

        await _deferredMessageMiddleware.InvokeAsync(state, cancellationToken).ConfigureAwait(false);

        return await _deferredMessageProcessorContext.GetResultAsync(state, cancellationToken).ConfigureAwait(false);
    }
}
