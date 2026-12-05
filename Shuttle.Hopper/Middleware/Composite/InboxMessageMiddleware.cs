using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IInboxMessageMiddleware : IMiddleware<InboxMessageState>
{
    Task<bool> InvokeAsync(InboxMessageState state, CancellationToken cancellationToken = default);
}

/// <summary>
///     Receives, and handles, the next message on an inbox.
/// </summary>
public class InboxMessageMiddleware(IServiceProvider serviceProvider) : Middleware<InboxMessageState>(serviceProvider), IInboxMessageMiddleware;
