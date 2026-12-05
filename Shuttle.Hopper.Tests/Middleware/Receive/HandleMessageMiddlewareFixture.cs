using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Shuttle.Middleware;
using Shuttle.Serialization;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class HandleMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_continue_when_no_message_handling_is_required_async()
    {
        var messageHandlerInvoker = new Mock<IMessageHandlerInvoker>();
        var serializer = new Mock<ISerializer>();

        var middleware = new HandleMessageMiddleware(Options.Create(new HopperOptions()), messageHandlerInvoker.Object, serializer.Object);

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState { TransportMessage = new() { ExpiresAt = DateTimeOffset.UtcNow.AddDays(-1) } });

        Assert.That(await middleware.ExecuteAsync(context), Is.True);

        messageHandlerInvoker.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_execute_successful_invoke_async()
    {
        var messageHandlerInvoker = new Mock<IMessageHandlerInvoker>();
        var serializer = new Mock<ISerializer>();

        var middleware = new HandleMessageMiddleware(Options.Create(new HopperOptions()), messageHandlerInvoker.Object, serializer.Object);

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = new(),
            Message = new object()
        });

        messageHandlerInvoker.Setup(m => m.InvokeAsync(It.IsAny<IMiddlewareContext<IInboxMessageState>>(), It.IsAny<CancellationToken>())).Returns(ValueTask.FromResult(true));

        Assert.That(await middleware.ExecuteAsync(context), Is.True);

        messageHandlerInvoker.Verify(m => m.InvokeAsync(It.IsAny<IMiddlewareContext<IInboxMessageState>>(), It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(context.State.MessageHandlerInvoked, Is.True);

        messageHandlerInvoker.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_execute_missing_handler_async()
    {
        var workTransport = new Mock<ITransport>();
        var errorTransport = new Mock<ITransport>();
        var messageHandlerInvoker = new Mock<IMessageHandlerInvoker>();
        var serializer = new Mock<ISerializer>();
        var counts = new EventCounts();

        var middleware = new HandleMessageMiddleware(Options.Create(counts.Attach(new())), messageHandlerInvoker.Object, serializer.Object);

        errorTransport.Setup(m => m.Uri).Returns(new TransportUri("transport://configuration/name"));

        var transportMessage = new TransportMessage();

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = transportMessage,
            Message = new object(),
            WorkTransport = workTransport.Object,
            ErrorTransport = errorTransport.Object
        });

        messageHandlerInvoker.Setup(m => m.InvokeAsync(It.IsAny<IMiddlewareContext<IInboxMessageState>>(), It.IsAny<CancellationToken>())).Returns(ValueTask.FromResult(false));

        Assert.That(await middleware.ExecuteAsync(context), Is.True);

        messageHandlerInvoker.Verify(m => m.InvokeAsync(It.IsAny<IMiddlewareContext<IInboxMessageState>>(), It.IsAny<CancellationToken>()));

        errorTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);
        serializer.Verify(m => m.SerializeAsync(transportMessage, It.IsAny<CancellationToken>()));

        Assert.That(context.State.MessageHandlerInvoked, Is.False);
        Assert.That(counts.MessageNotHandled, Is.EqualTo(1));
        Assert.That(counts.HandlerException, Is.Zero);

        messageHandlerInvoker.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_remove_messages_not_handled_async()
    {
        var workTransport = new Mock<ITransport>();
        var messageHandlerInvoker = new Mock<IMessageHandlerInvoker>();
        var serializer = new Mock<ISerializer>();
        var counts = new EventCounts();

        var middleware = new HandleMessageMiddleware(Options.Create(counts.Attach(new() { RemoveMessagesNotHandled = true })), messageHandlerInvoker.Object, serializer.Object);

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = new(),
            Message = new object(),
            WorkTransport = workTransport.Object
        });

        messageHandlerInvoker.Setup(m => m.InvokeAsync(It.IsAny<IMiddlewareContext<IInboxMessageState>>(), It.IsAny<CancellationToken>())).Returns(ValueTask.FromResult(false));

        Assert.That(await middleware.ExecuteAsync(context), Is.True);

        messageHandlerInvoker.Verify(m => m.InvokeAsync(It.IsAny<IMiddlewareContext<IInboxMessageState>>(), It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(context.State.MessageHandlerInvoked, Is.False);
        Assert.That(counts.MessageNotHandled, Is.EqualTo(1));
        Assert.That(counts.HandlerException, Is.Zero);

        messageHandlerInvoker.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_fail_on_missing_error_transport_async()
    {
        var workTransport = new Mock<ITransport>();
        var messageHandlerInvoker = new Mock<IMessageHandlerInvoker>();
        var serializer = new Mock<ISerializer>();
        var counts = new EventCounts();

        var middleware = new HandleMessageMiddleware(Options.Create(counts.Attach(new())), messageHandlerInvoker.Object, serializer.Object);

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = new(),
            Message = new object(),
            WorkTransport = workTransport.Object
        });

        messageHandlerInvoker.Setup(m => m.InvokeAsync(It.IsAny<IMiddlewareContext<IInboxMessageState>>(), It.IsAny<CancellationToken>())).Returns(ValueTask.FromResult(false));

        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.ExecuteAsync(context));

        messageHandlerInvoker.Verify(m => m.InvokeAsync(It.IsAny<IMiddlewareContext<IInboxMessageState>>(), It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(context.State.MessageHandlerInvoked, Is.False);
        Assert.That(counts.MessageNotHandled, Is.EqualTo(1));
        Assert.That(counts.HandlerException, Is.EqualTo(1));

        messageHandlerInvoker.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
    }

    private class EventCounts
    {
        public int HandlerException { get; private set; }
        public int MessageNotHandled { get; private set; }

        public HopperOptions Attach(HopperOptions hopperOptions)
        {
            hopperOptions.MessageNotHandled += async (_, _) =>
            {
                MessageNotHandled++;

                await Task.CompletedTask;
            };

            hopperOptions.HandlerException += async (_, _) =>
            {
                HandlerException++;

                await Task.CompletedTask;
            };

            return hopperOptions;
        }
    }
}
