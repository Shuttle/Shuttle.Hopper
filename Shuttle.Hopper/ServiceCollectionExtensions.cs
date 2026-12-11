using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;
using Shuttle.Platform;
using Shuttle.Serialization;
using Shuttle.Threading;

namespace Shuttle.Hopper;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public HopperBuilder AddHopper(Action<HopperOptions>? configureOptions = null)
        {
            var builder = new HopperBuilder(Guard.AgainstNull(services));

            services.AddOptions();
            services.AddOptions<HopperOptions>().Configure(options =>
            {
                configureOptions?.Invoke(options);

                options.Subscription.MessageTypes.AddRange(builder.SubscriptionMessageTypes);

                // Inbox names are case-insensitive, also when the dictionary has been replaced.
                if (!Equals(options.AdditionalInboxes.Comparer, StringComparer.OrdinalIgnoreCase))
                {
                    options.AdditionalInboxes = new(options.AdditionalInboxes, StringComparer.OrdinalIgnoreCase);
                }

                foreach (var (name, configureInboxOptions) in builder.AdditionalInboxes)
                {
                    if (!options.AdditionalInboxes.TryGetValue(name, out var inboxOptions))
                    {
                        inboxOptions = new();
                        options.AdditionalInboxes.Add(name, inboxOptions);
                    }

                    configureInboxOptions?.Invoke(inboxOptions);
                }
            });

            services.TryAddSingleton<IEnvironmentService, EnvironmentService>();
            services.TryAddSingleton<IProcessService, ProcessService>();
            services.TryAddSingleton<ISerializer, JsonSerializer>();
            services.TryAddSingleton<IBusPolicy, DefaultBusPolicy>();
            services.TryAddSingleton<IMessageRouteProvider, MessageRouteProvider>();
            services.TryAddSingleton<IIdentityProvider, DefaultIdentityProvider>();
            services.TryAddSingleton<IUriResolver, UriResolver>();
            services.TryAddSingleton<ITransportService, TransportService>();
            services.TryAddSingleton<ITransportFactoryService, TransportFactoryService>();
            services.TryAddSingleton<ISubscriptionService, SubscriptionService>();
            services.TryAddSingleton<ISubscriptionQuery, NullSubscriptionQuery>();
            services.TryAddSingleton<IBusConfiguration, BusConfiguration>();
            services.TryAddSingleton<IMemoryCache, MemoryCache>();

            services.TryAddSingleton<IDeferredMessageProcessorContext, DeferredMessageProcessorContext>();
            services.TryAddKeyedScoped<IProcessor>("DeferredMessageProcessor", (serviceProvider, _) =>
            {
                var busConfiguration = serviceProvider.GetRequiredService<IBusConfiguration>();
                var inbox = Guard.AgainstNull(busConfiguration.Inbox);

                // Due deferred messages for an additional inbox that shares the primary inbox's deferred transport
                // are returned to the work transport of that additional inbox.
                var additionalInboxWorkTransports = busConfiguration.AdditionalInboxes.Values
                    .Where(item => item.DeferredTransport == inbox.DeferredTransport)
                    .Select(item => Guard.AgainstNull(item.WorkTransport))
                    .ToList();

                return new DeferredMessageProcessor(serviceProvider.GetRequiredService<IDeferredMessageMiddleware>(), serviceProvider.GetRequiredService<IDeferredMessageProcessorContext>(), () => new(inbox, additionalInboxWorkTransports));
            });

            services.TryAddKeyedScoped<IProcessor>("InboxProcessor", (serviceProvider, _) =>
            {
                var inbox = Guard.AgainstNull(serviceProvider.GetRequiredService<IBusConfiguration>().Inbox);
                var inboxOptions = serviceProvider.GetRequiredService<IOptions<HopperOptions>>().Value.Inbox;

                return new InboxProcessor(serviceProvider.GetRequiredService<IInboxMessageMiddleware>(), () => new(inbox, inboxOptions));
            });

            services.TryAddKeyedScoped<IProcessor>("OutboxProcessor", (serviceProvider, _) =>
            {
                var outbox = Guard.AgainstNull(serviceProvider.GetRequiredService<IBusConfiguration>().Outbox);
                var outboxOptions = serviceProvider.GetRequiredService<IOptions<HopperOptions>>().Value.Outbox;

                return new OutboxProcessor(serviceProvider.GetRequiredService<IOutboxMiddleware>(), () => new(outbox, outboxOptions));
            });

            // `AddHopper` may be called more than once (e.g. by a transport's configuration and again by a fixture), whereas
            // a middleware definition may only be registered once.
            if (services.All(descriptor => descriptor.ServiceType != typeof(HopperMiddlewareRegistration)))
            {
                services.AddSingleton<HopperMiddlewareRegistration>();

                services.AddMiddleware()
                    .AddMiddlewareFrom(typeof(Bus).Assembly)
                    .AddMiddleware<StartupMiddleware>(definition => definition
                        .Add<IConfigureBusMiddleware>()
                        .Add<ICreatePhysicalTransportsMiddleware>()
                        .Add<IConfigureThreadPoolsMiddleware>()
                        .Add<IStartThreadPoolsMiddleware>())
                    .AddMiddleware<ShutdownMiddleware>(definition => definition
                        .Add<IDisposeTransportsMiddleware>())
                    .AddMiddleware<InboxMessageMiddleware>(definition => definition
                        .Add<IReceiveFailureMiddleware>()
                        .Add<IReceiveWorkMessageMiddleware>()
                        .Add<IDeserializeTransportMessageMiddleware>()
                        .Add<IDeferTransportMessageMiddleware>()
                        .Add<IDeserializeMessageMiddleware>()
                        .Add<IHandleMessageMiddleware>()
                        .Add<IAcknowledgeMessageMiddleware>())
                    .AddMiddleware<DeferredMessageMiddleware>(definition => definition
                        .Add<IDeferredMessageFailureMiddleware>()
                        .Add<IReceiveDeferredMessageMiddleware>()
                        .Add<IDeserializeTransportMessageMiddleware>()
                        .Add<IProcessDeferredMessageMiddleware>())
                    .AddMiddleware<OutboxMiddleware>(definition => definition
                        .Add<IOutboxFailureMiddleware>()
                        .Add<IReceiveWorkMessageMiddleware>()
                        .Add<IDeserializeTransportMessageMiddleware>()
                        .Add<ISendOutboxMessageMiddleware>()
                        .Add<IAcknowledgeMessageMiddleware>())
                    .AddMiddleware<TransportMessageMiddleware>(definition => definition
                        .Add<IAssembleMessageMiddleware>()
                        .Add<ISerializeMessageMiddleware>())
                    .AddMiddleware<DispatchTransportMessageMiddleware>(definition => definition
                        .Add<IFindMessageRouteMiddleware>()
                        .Add<ISerializeTransportMessageMiddleware>()
                        .Add<ISendTransportMessageMiddleware>());
            }

            services
                .AddThreading()
                .ConfigureProcessor("InboxProcessor", (options, serviceProvider) =>
                {
                    var hopperOptions = serviceProvider.GetRequiredService<IOptions<HopperOptions>>().Value;
                    options.Durations = hopperOptions.Inbox.IdleDurations.Count > 0
                        ? hopperOptions.Inbox.IdleDurations
                        : HopperOptions.DefaultIdleDurations.ToList();
                })
                .ConfigureProcessor("OutboxProcessor", (options, serviceProvider) =>
                {
                    var hopperOptions = serviceProvider.GetRequiredService<IOptions<HopperOptions>>().Value;
                    options.Durations = hopperOptions.Outbox.IdleDurations.Count > 0
                        ? hopperOptions.Outbox.IdleDurations
                        : HopperOptions.DefaultIdleDurations.ToList();
                })
                .ConfigureProcessor("DeferredMessageProcessor", (options, serviceProvider) =>
                {
                    var hopperOptions = serviceProvider.GetRequiredService<IOptions<HopperOptions>>().Value;
                    options.Durations = [hopperOptions.Inbox.DeferredMessageProcessorIdleDuration];
                });

            services.TryAddSingleton<IContextMessageHandlerDelegateRegistry>(_ => new ContextMessageHandlerDelegateRegistry(builder.GetMessageHandlerDelegates()));
            services.TryAddSingleton<IMessageHandlerDelegateRegistry>(_ => new MessageHandlerDelegateRegistry(builder.GetDirectMessageHandlerDelegates()));

            services.TryAddSingleton<IMessageHandlerInvoker, MessageHandlerInvoker>();
            services.TryAddScoped<IMessageSender, MessageSender>();
            services.TryAddScoped<IMessageSenderContext, MessageSenderContext>();
            services.TryAddScoped<IBus, Bus>();
            services.TryAddSingleton<IBusControl, BusControl>();
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, BusHostedService>());

            return builder;
        }
    }
}

/// <summary>
///     Marks that the Hopper middleware definitions have been registered.
/// </summary>
internal sealed class HopperMiddlewareRegistration;
