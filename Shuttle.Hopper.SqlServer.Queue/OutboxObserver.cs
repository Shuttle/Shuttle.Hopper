using Microsoft.EntityFrameworkCore;
using Shuttle.Pipelines;

namespace Shuttle.Hopper.SqlServer.Queue;

public class OutboxObserver<TDbContext>(TDbContext dbContext) : IPipelineObserver<OutboxGetTransaction> where TDbContext : DbContext
{
    public Task ExecuteAsync(IPipelineContext<OutboxGetTransaction> pipelineContext, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(pipelineContext);

        // The pipeline instance (and its state) is reused across executions, so the transaction of the current execution replaces any previous one.
        pipelineContext.Pipeline.State.Replace(StateKeys.DbContextTransaction, dbContext.Database.CurrentTransaction);

        return Task.CompletedTask;
    }
}