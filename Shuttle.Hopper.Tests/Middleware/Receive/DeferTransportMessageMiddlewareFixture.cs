using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class DeferTransportMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_continue_when_message_does_not_need_to_be_deferred_async()
    {
        var deferredMessageProcessorContext = new Mock<IDeferredMessageProcessorContext>();
        var workTransport = new Mock<ITransport>();
        var deferredTransport = new Mock<ITransport>();

        var middleware = new DeferTransportMessageMiddleware(Options.Create(new HopperOptions()), deferredMessageProcessorContext.Object);

        workTransport.Setup(m => m.Type).Returns(TransportType.Queue);

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = new(),
            WorkTransport = workTransport.Object,
            DeferredTransport = deferredTransport.Object
        });

        Assert.That(await middleware.ExecuteAsync(context), Is.True);
        Assert.That(context.Aborted, Is.False);

        deferredTransport.VerifyNoOtherCalls();
        deferredMessageProcessorContext.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_continue_when_the_work_transport_is_a_stream_async()
    {
        var deferredMessageProcessorContext = new Mock<IDeferredMessageProcessorContext>();
        var workTransport = new Mock<ITransport>();
        var deferredTransport = new Mock<ITransport>();

        var middleware = new DeferTransportMessageMiddleware(Options.Create(new HopperOptions()), deferredMessageProcessorContext.Object);

        workTransport.Setup(m => m.Type).Returns(TransportType.Stream);

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = new() { IgnoreUntil = DateTimeOffset.UtcNow.AddDays(1) },
            WorkTransport = workTransport.Object,
            DeferredTransport = deferredTransport.Object
        });

        Assert.That(await middleware.ExecuteAsync(context), Is.True);
        Assert.That(context.Aborted, Is.False);

        deferredTransport.VerifyNoOtherCalls();
        deferredMessageProcessorContext.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_defer_message_to_work_transport_async()
    {
        var deferredMessageProcessorContext = new Mock<IDeferredMessageProcessorContext>();
        var workTransport = new Mock<ITransport>();

        var middleware = new DeferTransportMessageMiddleware(Options.Create(new HopperOptions()), deferredMessageProcessorContext.Object);

        var receivedMessage = new ReceivedMessage(new MemoryStream(), Guid.NewGuid());

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = new() { IgnoreUntil = DateTimeOffset.UtcNow.AddDays(1) },
            ReceivedMessage = receivedMessage,
            WorkTransport = workTransport.Object
        });

        workTransport.Setup(m => m.Type).Returns(TransportType.Queue);

        var nextInvoked = await middleware.ExecuteAsync(context);

        workTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);
        workTransport.Verify(m => m.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, It.IsAny<CancellationToken>()), Times.Once);

        workTransport.Verify(m => m.Type, Times.Once);

        Assert.That(nextInvoked, Is.False);
        Assert.That(context.Aborted, Is.True);

        workTransport.VerifyNoOtherCalls();
        deferredMessageProcessorContext.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_defer_message_to_deferred_transport_async()
    {
        var deferredMessageProcessorContext = new Mock<IDeferredMessageProcessorContext>();
        var workTransport = new Mock<ITransport>();
        var deferredTransport = new Mock<ITransport>();

        var middleware = new DeferTransportMessageMiddleware(Options.Create(new HopperOptions()), deferredMessageProcessorContext.Object);

        var receivedMessage = new ReceivedMessage(new MemoryStream(), Guid.NewGuid());

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = new() { IgnoreUntil = DateTimeOffset.Now.AddDays(1) },
            ReceivedMessage = receivedMessage,
            WorkTransport = workTransport.Object,
            DeferredTransport = deferredTransport.Object
        });

        var nextInvoked = await middleware.ExecuteAsync(context);

        deferredTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);
        workTransport.Verify(m => m.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, It.IsAny<CancellationToken>()), Times.Once);
        deferredMessageProcessorContext.Verify(m => m.MessageDeferredAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);

        workTransport.Verify(m => m.Type, Times.Once);

        Assert.That(nextInvoked, Is.False);
        Assert.That(context.Aborted, Is.True);

        workTransport.VerifyNoOtherCalls();
        deferredTransport.VerifyNoOtherCalls();
        deferredMessageProcessorContext.VerifyNoOtherCalls();
    }
}
