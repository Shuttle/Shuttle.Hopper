using Microsoft.EntityFrameworkCore.Storage;

namespace Shuttle.Hopper.SqlServer.Queue;

/// <summary>
///     The `DbContext` transaction that a message sent to the outbox enlists in; set in `IMiddlewareContext.Features` by
///     the `OutboxTransactionMiddleware{TDbContext}`.
/// </summary>
public class OutboxTransactionFeature(IDbContextTransaction? transaction)
{
    public IDbContextTransaction? Transaction { get; } = transaction;
}
