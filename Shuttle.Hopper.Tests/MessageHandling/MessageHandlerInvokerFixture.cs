using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using Shuttle.Streams;

namespace Shuttle.Hopper.Tests.MessageHandling;

[TestFixture]
public class MessageHandlerInvokerFixture
{
    [Test]
    public async Task Should_be_able_to_invoke_message_handler_async()
    {
        var serviceProvider = new ServiceCollection()
            .AddSingleton(typeof(IMessageHandler<>).MakeGenericType(typeof(WorkMessage)), typeof(WorkHandler))
            .AddScoped<IMessageSenderContext, MessageSenderContext>()
            .AddScoped<IMessageSender, MessageSender>()
            .AddScoped<ITransportMessageMiddleware>(_ => new Mock<ITransportMessageMiddleware>().Object)
            .AddScoped<IDispatchTransportMessageMiddleware>(_ => new Mock<IDispatchTransportMessageMiddleware>().Object)
            .AddSingleton<ISubscriptionService>(_ => new Mock<ISubscriptionService>().Object)
            .BuildServiceProvider();

        var invoker = new MessageHandlerInvoker(new ContextMessageHandlerDelegateRegistry(new Dictionary<Type, MessageHandlerDelegate>()), new MessageHandlerDelegateRegistry(new ConcurrentDictionary<Type, DirectMessageHandlerDelegate>()));

        var transportMessage = new TransportMessage
        {
            Message = await Stream.Null.ToBytesAsync()
        };

        var context = MiddlewareFixture.CreateContext<IInboxMessageState>(new TestInboxMessageState
        {
            Message = new WorkMessage(),
            TransportMessage = transportMessage
        }, serviceProvider);

        Assert.That(await invoker.InvokeAsync(context), Is.True);
    }

    [Test]
    public async Task Should_be_able_to_invoke_context_delegate_async()
    {
        var services = new ServiceCollection();

        var builder = new HopperBuilder(services)
            .AddMessageHandler(async (WorkMessage message) =>
            {
                Console.WriteLine($@"[work-message] : guid = {message.Guid}");

                await Task.CompletedTask;
            });

        services
            .AddScoped<IMessageSenderContext, MessageSenderContext>()
            .AddScoped<IMessageSender, MessageSender>()
            .AddScoped<ITransportMessageMiddleware>(_ => new Mock<ITransportMessageMiddleware>().Object)
            .AddScoped<IDispatchTransportMessageMiddleware>(_ => new Mock<IDispatchTransportMessageMiddleware>().Object)
            .AddSingleton<ISubscriptionService>(_ => new Mock<ISubscriptionService>().Object);

        var serviceProvider = services.BuildServiceProvider();

        var invoker = new MessageHandlerInvoker(new ContextMessageHandlerDelegateRegistry(new Dictionary<Type, MessageHandlerDelegate>()), new MessageHandlerDelegateRegistry(builder.GetDirectMessageHandlerDelegates()));

        var transportMessage = new TransportMessage
        {
            Message = await Stream.Null.ToBytesAsync()
        };

        var context = MiddlewareFixture.CreateContext<IInboxMessageState>(new TestInboxMessageState
        {
            Message = new WorkMessage(),
            TransportMessage = transportMessage
        }, serviceProvider);

        Assert.That(await invoker.InvokeAsync(context), Is.True);
    }

    [Test]
    public async Task Should_be_able_to_invoke_message_delegate_async()
    {
        var services = new ServiceCollection();

        var builder = new HopperBuilder(services)
            .AddMessageHandler(async (WorkMessage message, CancellationToken cancellationToken) =>
            {
                Console.WriteLine($@"[work-message] : guid = {message.Guid}");

                await Task.Delay(TimeSpan.Zero, cancellationToken);
            });

        services
            .AddScoped<IMessageSenderContext, MessageSenderContext>()
            .AddScoped<IMessageSender, MessageSender>()
            .AddScoped<ITransportMessageMiddleware>(_ => new Mock<ITransportMessageMiddleware>().Object)
            .AddScoped<IDispatchTransportMessageMiddleware>(_ => new Mock<IDispatchTransportMessageMiddleware>().Object)
            .AddSingleton<ISubscriptionService>(_ => new Mock<ISubscriptionService>().Object);

        var serviceProvider = services.BuildServiceProvider();

        var invoker = new MessageHandlerInvoker(new ContextMessageHandlerDelegateRegistry(new Dictionary<Type, MessageHandlerDelegate>()), new MessageHandlerDelegateRegistry(builder.GetDirectMessageHandlerDelegates()));

        var transportMessage = new TransportMessage
        {
            Message = await Stream.Null.ToBytesAsync()
        };

        var context = MiddlewareFixture.CreateContext<IInboxMessageState>(new TestInboxMessageState
        {
            Message = new WorkMessage(),
            TransportMessage = transportMessage
        }, serviceProvider);

        Assert.That(await invoker.InvokeAsync(context), Is.True);
    }
}