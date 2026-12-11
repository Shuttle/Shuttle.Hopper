using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.SqlServer.Queue;

public class SqlServerQueueBuilder(IServiceCollection services)
{
    public IServiceCollection Services { get; } = Guard.AgainstNull(services);

    public SqlServerQueueBuilder Configure(string name, Action<SqlServerQueueOptions> configureOptions)
    {
        Guard.AgainstNull(services)
            .AddOptions<SqlServerQueueOptions>(Guard.AgainstEmpty(name))
            .Configure(Guard.AgainstNull(configureOptions));

        return this;
    }

    public SqlServerQueueBuilder UseOutboxDbContext<TDbContext>() where TDbContext : DbContext
    {
        Services.AddMiddleware()
            .AddMiddleware<OutboxTransactionMiddleware<TDbContext>, OutboxTransactionMiddleware<TDbContext>>()
            .ConfigureMiddleware<DispatchTransportMessageMiddleware>(definition => definition.InsertBefore<ISendTransportMessageMiddleware, OutboxTransactionMiddleware<TDbContext>>());

        return this;
    }
}