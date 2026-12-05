using Microsoft.EntityFrameworkCore;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.SqlServer.Queue;

/// <summary>
///     Makes the current transaction of the `TDbContext` available to the SQL Server outbox, so that a message sent to the
///     outbox is committed, or rolled back, along with the `TDbContext`.
/// </summary>
public class OutboxTransactionMiddleware<TDbContext>(TDbContext dbContext) : IMiddleware<object> where TDbContext : DbContext
{
    private readonly TDbContext _dbContext = Guard.AgainstNull(dbContext);

    public async Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(context).Features.Set(new OutboxTransactionFeature(_dbContext.Database.CurrentTransaction));

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
