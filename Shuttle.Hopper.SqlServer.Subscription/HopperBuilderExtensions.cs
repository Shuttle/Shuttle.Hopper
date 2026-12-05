using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shuttle.Middleware;

namespace Shuttle.Hopper.SqlServer.Subscription;

public static class HopperBuilderExtensions
{
    extension(HopperBuilder hopperBuilder)
    {
        public HopperBuilder UseSqlServerSubscription(Action<SqlServerSubscriptionOptions>? configureOptions)
        {
            var services = hopperBuilder.Services;

            services.AddOptions<SqlServerSubscriptionOptions>().Configure(options =>
            {
                configureOptions?.Invoke(options);
            });

            services.AddSingleton<IValidateOptions<SqlServerSubscriptionOptions>, SqlServerSubscriptionOptionsValidator>();

            services.AddSingleton<ISubscriptionQuery, SubscriptionQuery>();

            // Runs once the processor thread pools have been started, as the last part of starting the bus.
            services.AddMiddleware()
                .AddMiddleware<ISubscriptionMiddleware, SubscriptionMiddleware>()
                .ConfigureMiddleware<StartupMiddleware>(definition => definition.Add<ISubscriptionMiddleware>());

            services.AddDbContextFactory<SqlServerSubscriptionDbContext>((serviceProvider, dbContextFactoryBuilder) =>
            {
                var options = serviceProvider.GetRequiredService<IOptions<SqlServerSubscriptionOptions>>();

                dbContextFactoryBuilder.UseSqlServer(options.Value.ConnectionString);
            });

            return hopperBuilder;
        }
    }
}