using Microsoft.Extensions.DependencyInjection;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.OpenTelemetry;

public static class HopperBuilderExtensions
{
    extension(HopperBuilder hopperBuilder)
    {
        public HopperBuilder AddOpenTelemetry()
        {
            var services = Guard.AgainstNull(hopperBuilder).Services;

            services.AddOptions<HopperOptions>().Configure(options => options.AddOpenTelemetryMetrics());

            services.AddMiddleware(options => options.AddOpenTelemetryTracing())
                .AddMiddleware<ITraceContextMiddleware, TraceContextMiddleware>()
                .AddMiddleware<IMessageActivityMiddleware, MessageActivityMiddleware>()
                .ConfigureMiddleware<TransportMessageMiddleware>(definition => definition.InsertAfter<IAssembleMessageMiddleware, ITraceContextMiddleware>())
                .ConfigureMiddleware<InboxMessageMiddleware>(definition => definition.InsertBefore<IHandleMessageMiddleware, IMessageActivityMiddleware>());

            return hopperBuilder;
        }
    }
}
