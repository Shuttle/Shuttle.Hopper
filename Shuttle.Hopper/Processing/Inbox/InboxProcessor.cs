using Shuttle.Contract;
using Shuttle.Threading;

namespace Shuttle.Hopper;

/// <param name="createState">Creates the state of each invocation, which binds the inbox that is processed.</param>
public class InboxProcessor(IInboxMessageMiddleware inboxMessageMiddleware, Func<InboxMessageState> createState) : IProcessor
{
    private readonly Func<InboxMessageState> _createState = Guard.AgainstNull(createState);
    private readonly IInboxMessageMiddleware _inboxMessageMiddleware = Guard.AgainstNull(inboxMessageMiddleware);

    public static string GetServiceKey(string inboxName)
    {
        return $"InboxProcessor:{Guard.AgainstEmpty(inboxName).ToLowerInvariant()}";
    }

    public async ValueTask<bool> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        var state = _createState();

        await _inboxMessageMiddleware.InvokeAsync(state, cancellationToken).ConfigureAwait(false);

        return state.ReceivedMessage != null;
    }
}
