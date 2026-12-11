using Moq;
using NUnit.Framework;
using Shuttle.Middleware;
using Shuttle.Serialization;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class OutboxFailureMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_continue_when_there_is_no_failure_async()
    {
        var busPolicy = new Mock<IBusPolicy>();
        var serializer = new Mock<ISerializer>();
        var workTransport = new Mock<ITransport>();

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState { WorkTransport = workTransport.Object });

        Assert.That(await new OutboxFailureMiddleware(busPolicy.Object, serializer.Object).ExecuteAsync(context), Is.True);
        Assert.That(context.Aborted, Is.False);

        busPolicy.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_skip_when_there_is_no_message_available_async()
    {
        var busPolicy = new Mock<IBusPolicy>();
        var serializer = new Mock<ISerializer>();
        var workTransport = new Mock<ITransport>();
        var errorTransport = new Mock<ITransport>();

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            WorkTransport = workTransport.Object,
            ErrorTransport = errorTransport.Object
        });

        await new OutboxFailureMiddleware(busPolicy.Object, serializer.Object).ExecuteAsync(context, ThrowingMiddlewareDelegate.Unrecoverable);

        Assert.That(context.Aborted, Is.True);

        busPolicy.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();
        errorTransport.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_release_when_there_is_no_transport_message_available_async()
    {
        var busPolicy = new Mock<IBusPolicy>();
        var serializer = new Mock<ISerializer>();
        var workTransport = new Mock<ITransport>();
        var errorTransport = new Mock<ITransport>();
        var receivedMessage = new ReceivedMessage(Stream.Null, Guid.NewGuid());

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            ReceivedMessage = receivedMessage,
            WorkTransport = workTransport.Object,
            ErrorTransport = errorTransport.Object
        });

        await new OutboxFailureMiddleware(busPolicy.Object, serializer.Object).ExecuteAsync(context, ThrowingMiddlewareDelegate.Unrecoverable);

        workTransport.Verify(m => m.ReleaseAsync(receivedMessage.AcknowledgementToken, context, It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(context.Aborted, Is.True);

        busPolicy.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();
        errorTransport.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_release_when_using_a_stream_async()
    {
        var busPolicy = new Mock<IBusPolicy>();
        var serializer = new Mock<ISerializer>();
        var workTransport = new Mock<ITransport>();
        var errorTransport = new Mock<ITransport>();
        var receivedMessage = new ReceivedMessage(Stream.Null, Guid.NewGuid());

        workTransport.Setup(m => m.Type).Returns(TransportType.Stream);

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = new(),
            ReceivedMessage = receivedMessage,
            WorkTransport = workTransport.Object,
            ErrorTransport = errorTransport.Object
        });

        await new OutboxFailureMiddleware(busPolicy.Object, serializer.Object).ExecuteAsync(context, ThrowingMiddlewareDelegate.Unrecoverable);

        workTransport.Verify(m => m.ReleaseAsync(receivedMessage.AcknowledgementToken, context, It.IsAny<CancellationToken>()), Times.Once);
        workTransport.Verify(m => m.Type, Times.Once);

        Assert.That(context.Aborted, Is.True);

        busPolicy.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();
        errorTransport.VerifyNoOtherCalls();
    }

    [TestCase(true, true)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public async Task Should_be_able_to_evaluate_failure_using_the_policy_async(bool retry, bool hasErrorTransport)
    {
        var busPolicy = new Mock<IBusPolicy>();
        var serializer = new Mock<ISerializer>();
        var workTransport = new Mock<ITransport>();
        var errorTransport = new Mock<ITransport>();
        var transportMessage = new TransportMessage();
        var receivedMessage = new ReceivedMessage(Stream.Null, Guid.NewGuid());

        workTransport.Setup(m => m.Type).Returns(TransportType.Queue);
        busPolicy.Setup(m => m.EvaluateOutboxFailure(It.IsAny<IMiddlewareContext<IMessageFailureState>>(), It.IsAny<Exception>()))
            .Returns(new MessageFailureAction(retry, TimeSpan.Zero));
        serializer.Setup(m => m.SerializeAsync(transportMessage, It.IsAny<CancellationToken>())).ReturnsAsync(new MemoryStream());

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = transportMessage,
            ReceivedMessage = receivedMessage,
            WorkTransport = workTransport.Object,
            ErrorTransport = hasErrorTransport ? errorTransport.Object : null
        });

        await new OutboxFailureMiddleware(busPolicy.Object, serializer.Object).ExecuteAsync(context, ThrowingMiddlewareDelegate.Unrecoverable);

        var sendTransport = retry || !hasErrorTransport ? workTransport : errorTransport;

        serializer.Verify(m => m.SerializeAsync(transportMessage, It.IsAny<CancellationToken>()), Times.Once);
        sendTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);
        workTransport.Verify(m => m.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, It.IsAny<CancellationToken>()), Times.Once);
        busPolicy.Verify(m => m.EvaluateOutboxFailure(It.IsAny<IMiddlewareContext<IMessageFailureState>>(), It.IsAny<Exception>()), Times.Once);
        workTransport.Verify(m => m.Type, Times.Once);

        Assert.That(context.Aborted, Is.True);
        Assert.That(transportMessage.FailureMessages, Has.Count.EqualTo(1));

        busPolicy.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();
        errorTransport.VerifyNoOtherCalls();
    }
}
