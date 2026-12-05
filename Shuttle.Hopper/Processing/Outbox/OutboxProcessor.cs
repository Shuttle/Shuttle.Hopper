using Shuttle.Contract;
using Shuttle.Threading;

namespace Shuttle.Hopper;

/// <param name="createState">Creates the state of each invocation, which binds the outbox that is processed.</param>
public class OutboxProcessor(IOutboxMiddleware outboxMiddleware, Func<OutboxState> createState) : IProcessor
{
    private readonly Func<OutboxState> _createState = Guard.AgainstNull(createState);
    private readonly IOutboxMiddleware _outboxMiddleware = Guard.AgainstNull(outboxMiddleware);

    public async ValueTask<bool> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var state = _createState();

        await _outboxMiddleware.InvokeAsync(state, cancellationToken).ConfigureAwait(false);

        return state.ReceivedMessage != null;
    }
}
