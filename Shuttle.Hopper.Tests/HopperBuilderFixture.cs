using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using Shuttle.Threading;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class HopperBuilderFixture
{
    [Test]
    public void Should_throw_when_registering_the_same_inbox_twice()
    {
        var builder = new ServiceCollection().AddHopper();

        builder.AddInbox("priority");

        Assert.Throws<InvalidOperationException>(() => builder.AddInbox("priority"));
        Assert.Throws<InvalidOperationException>(() => builder.AddInbox("PRIORITY"));
    }

    [Test]
    public void Should_register_keyed_processor_and_idle_options_for_an_additional_inbox()
    {
        var serviceProvider = new ServiceCollection()
            .AddHopper()
            .AddInbox("Priority")
            .Services
            .BuildServiceProvider();

        var serviceKey = InboxProcessor.GetServiceKey("priority");

        Assert.That(serviceKey, Is.EqualTo("InboxProcessor:priority"));
        Assert.That(serviceProvider.GetRequiredService<IServiceProviderIsKeyedService>().IsKeyedService(typeof(IProcessor), serviceKey), Is.True);
        Assert.That(serviceProvider.GetRequiredService<IOptionsMonitor<ProcessorIdleOptions>>().Get(serviceKey).Durations, Is.Not.Empty);
    }

    [Test]
    public void Should_merge_code_configuration_into_configured_additional_inbox()
    {
        var serviceProvider = new ServiceCollection()
            .AddHopper(options =>
            {
                options.AdditionalInboxes = new()
                {
                    ["priority"] = new() { ThreadCount = 2 }
                };
            })
            .AddInbox("PRIORITY", options => options.WorkTransportUri = new("memory://memory/work-priority"))
            .Services
            .BuildServiceProvider();

        var options = serviceProvider.GetRequiredService<IOptions<HopperOptions>>().Value;

        Assert.That(options.AdditionalInboxes, Has.Count.EqualTo(1));
        Assert.That(options.AdditionalInboxes["Priority"].ThreadCount, Is.EqualTo(2));
        Assert.That(options.AdditionalInboxes["Priority"].WorkTransportUri, Is.EqualTo(new Uri("memory://memory/work-priority")));
    }

    public class DerivedInterfaceMessage;

    public interface IDerivedInterfaceMessageHandler : IMessageHandler<DerivedInterfaceMessage>;

    public class DerivedInterfaceMessageHandler : IDerivedInterfaceMessageHandler
    {
        public Task HandleAsync(DerivedInterfaceMessage message, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    [Test]
    public void Should_register_a_handler_that_implements_a_non_generic_handler_interface()
    {
        var services = new ServiceCollection();

        services.AddHopper().AddMessageHandler<DerivedInterfaceMessageHandler>();

        Assert.That(services.Count(item => item.ServiceType == typeof(IMessageHandler<DerivedInterfaceMessage>) && item.ImplementationType == typeof(DerivedInterfaceMessageHandler)), Is.EqualTo(1));
    }

    [Test]
    public void Should_register_a_direct_handler_instance_as_a_direct_message_handler()
    {
        var services = new ServiceCollection();

        var handler = new DerivedInterfaceMessageHandler();

        services.AddHopper().AddMessageHandler(handler);

        Assert.That(services.Any(item => item.ServiceType == typeof(IContextMessageHandler<DerivedInterfaceMessage>)), Is.False);

        using var serviceProvider = services.BuildServiceProvider();

        Assert.That(serviceProvider.GetService<IMessageHandler<DerivedInterfaceMessage>>(), Is.SameAs(handler));
    }

    public class InstanceMessage;

    // The constructor argument is not registered, so the container cannot create this handler.
    public class InstanceContextMessageHandler(string name) : IContextMessageHandler<InstanceMessage>
    {
        public string Name { get; } = name;

        public Task HandleAsync(IHandlerContext<InstanceMessage> context, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    [Test]
    public void Should_use_the_given_context_message_handler_instance()
    {
        var services = new ServiceCollection();
        var handler = new InstanceContextMessageHandler("handler");

        services.AddHopper().AddMessageHandler(handler);

        using var serviceProvider = services.BuildServiceProvider();

        Assert.That(serviceProvider.GetService<IContextMessageHandler<InstanceMessage>>(), Is.SameAs(handler));
    }

    [Test]
    public void Should_throw_when_registering_the_same_message_handler_twice()
    {
        var typeBuilder = new ServiceCollection().AddHopper().AddMessageHandler<DerivedInterfaceMessageHandler>();

        Assert.Throws<InvalidOperationException>(() => typeBuilder.AddMessageHandler<DerivedInterfaceMessageHandler>());
        Assert.Throws<InvalidOperationException>(() => typeBuilder.AddMessageHandler(new DerivedInterfaceMessageHandler()));

        var instanceBuilder = new ServiceCollection().AddHopper().AddMessageHandler(new InstanceContextMessageHandler("one"));

        Assert.Throws<InvalidOperationException>(() => instanceBuilder.AddMessageHandler(new InstanceContextMessageHandler("two")));
        Assert.Throws<InvalidOperationException>(() => instanceBuilder.AddMessageHandler<InstanceContextMessageHandler>());
    }

    [Test]
    public void Should_ignore_registered_message_handlers_when_adding_from_an_assembly()
    {
        var services = new ServiceCollection();
        var assembly = typeof(DerivedInterfaceMessageHandler).Assembly;

        services.AddHopper()
            .AddMessageHandler<DerivedInterfaceMessageHandler>(ServiceLifetime.Singleton)
            .AddMessageHandlersFrom(assembly)
            .AddMessageHandlersFrom(assembly);

        var serviceDescriptor = services.Single(item => item.ServiceType == typeof(IMessageHandler<DerivedInterfaceMessage>));

        Assert.That(serviceDescriptor.Lifetime, Is.EqualTo(ServiceLifetime.Singleton));
    }
}
