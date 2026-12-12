using System.Diagnostics;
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
                .ConfigureMiddleware<InboxMessageMiddleware>(definition => definition.InsertBefore<IHandleMessageMiddleware, IMessageActivityMiddleware>())
                .AddCompositeActivity<StartupMiddleware>()
                .AddCompositeActivity<ShutdownMiddleware>()
                .AddCompositeActivity<InboxMessageMiddleware>()
                .AddCompositeActivity<DeferredMessageMiddleware>()
                .AddCompositeActivity<OutboxMiddleware>()
                .AddCompositeActivity<TransportMessageMiddleware>(ActivityKind.Producer)
                .AddCompositeActivity<DispatchTransportMessageMiddleware>(ActivityKind.Producer, true);

            return hopperBuilder;
        }
    }

    extension(MiddlewareBuilder middlewareBuilder)
    {
        /// <summary>
        ///     Inserts a `CompositeActivityMiddleware` before the first middleware (anchor) of the composite middleware's
        ///     definition, so that the activity wraps the whole chain.
        /// </summary>
        private MiddlewareBuilder AddCompositeActivity<TComposite>(ActivityKind kind = ActivityKind.Internal, bool parentFromTransportMessage = false) where TComposite : class
        {
            var middleware = new CompositeActivityMiddleware(typeof(TComposite).Name, kind, parentFromTransportMessage);

            return middlewareBuilder.ConfigureMiddleware<TComposite>(definition =>
            {
                var anchor = definition.Middleware.FirstOrDefault(descriptor => descriptor.IsAnchor);

                if (anchor != null)
                {
                    definition.InsertBefore<object>(anchor.MiddlewareType, middleware.InvokeAsync);
                }
                else if (definition.Middleware.Count == 0)
                {
                    definition.Add<object>(middleware.InvokeAsync);
                }
            });
        }
    }
}
