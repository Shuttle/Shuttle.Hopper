using Moq;
using NUnit.Framework;
using Shuttle.Middleware;
using Shuttle.Serialization;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class ReceiveFailureMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_move_message_to_error_transport_when_UnrecoverableHandlerException_is_thrown_async()
    {
        var policy = new Mock<IBusPolicy>();

        policy.Setup(m => m.EvaluateMessageHandlingFailure(It.IsAny<IMiddlewareContext<IMessageFailureState>>(), It.IsAny<Exception>()))
            .Returns(new MessageFailureAction(true, TimeSpan.Zero));

        var workTransport = new Mock<ITransport>();
        var errorTransport = new Mock<ITransport>();

        workTransport.Setup(m => m.Type).Returns(TransportType.Queue);
        errorTransport.Setup(m => m.Uri).Returns(new TransportUri("transport://configuration/some-transport"));

        var receivedMessage = new ReceivedMessage(Stream.Null, Guid.NewGuid());

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            ReceivedMessage = receivedMessage,
            TransportMessage = new(),
            WorkTransport = workTransport.Object,
            ErrorTransport = errorTransport.Object
        });

        await new ReceiveFailureMiddleware(policy.Object, new Mock<ISerializer>().Object).ExecuteAsync(context, ThrowingMiddlewareDelegate.Unrecoverable);

        workTransport.Verify(m => m.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, It.IsAny<CancellationToken>()), Times.Once);
        workTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), It.IsAny<IMiddlewareContext>(), It.IsAny<CancellationToken>()), Times.Never);
        errorTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(context.Aborted, Is.True);
    }

    [Test]
    public async Task Should_be_able_to_continue_when_there_is_no_failure_async()
    {
        var policy = new Mock<IBusPolicy>();
        var workTransport = new Mock<ITransport>();

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState { WorkTransport = workTransport.Object });

        Assert.That(await new ReceiveFailureMiddleware(policy.Object, new Mock<ISerializer>().Object).ExecuteAsync(context), Is.True);
        Assert.That(context.Aborted, Is.False);

        policy.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_not_handle_cancellation_async()
    {
        var policy = new Mock<IBusPolicy>();
        var workTransport = new Mock<ITransport>();
        using var cancellationTokenSource = new CancellationTokenSource();

        cancellationTokenSource.Cancel();

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            ReceivedMessage = new(Stream.Null, Guid.NewGuid()),
            WorkTransport = workTransport.Object
        });

        await Assert.CatchAsync<OperationCanceledException>(() => new ReceiveFailureMiddleware(policy.Object, new Mock<ISerializer>().Object).ExecuteAsync(context, token => Task.FromCanceled(token), cancellationTokenSource.Token));

        Assert.That(context.Aborted, Is.False);

        policy.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();
    }
}
