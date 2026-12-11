using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IOutboxMiddleware : IMiddleware<OutboxState>
{
    Task<bool> InvokeAsync(OutboxState state, CancellationToken cancellationToken = default);
}

/// <summary>
///     Sends the next message on the outbox to its recipient.
/// </summary>
public class OutboxMiddleware(IServiceProvider serviceProvider) : Middleware<OutboxState>(serviceProvider), IOutboxMiddleware;
