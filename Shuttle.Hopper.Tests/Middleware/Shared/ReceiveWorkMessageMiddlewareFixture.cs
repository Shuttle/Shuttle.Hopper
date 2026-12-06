using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class ReceiveWorkMessageMiddlewareFixture
{
    [Test]
    public void Should_not_be_able_to_create_state_without_a_work_transport()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => MiddlewareFixture.CreateInboxMessageState(null!))!;

        Assert.That(exception.Message, Contains.Substring(nameof(IReceivedMessageState.WorkTransport)));
    }

    [Test]
    public async Task Should_be_able_to_abort_when_no_message_is_available_async()
    {
        var workTransport = new Mock<ITransport>();
        var context = MiddlewareFixture.CreateContext(MiddlewareFixture.CreateInboxMessageState(workTransport.Object));

        workTransport.Setup(m => m.ReceiveAsync(context, CancellationToken.None)).Returns(Task.FromResult(null as ReceivedMessage));

        var nextInvoked = await new ReceiveWorkMessageMiddleware().ExecuteAsync(context);

        workTransport.Verify(m => m.ReceiveAsync(context, CancellationToken.None), Times.Once);

        Assert.That(nextInvoked, Is.False);
        Assert.That(context.Aborted, Is.True);
        Assert.That(context.State.ReceivedMessage, Is.Null);

        workTransport.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_return_received_message_async()
    {
        var workTransport = new Mock<ITransport>();
        var context = MiddlewareFixture.CreateContext(MiddlewareFixture.CreateInboxMessageState(workTransport.Object));
        var receivedMessage = new ReceivedMessage(Stream.Null, Guid.NewGuid());

        workTransport.Setup(m => m.ReceiveAsync(context, CancellationToken.None)).Returns(Task.FromResult(receivedMessage)!);

        var nextInvoked = await new ReceiveWorkMessageMiddleware().ExecuteAsync(context);

        workTransport.Verify(m => m.ReceiveAsync(context, CancellationToken.None), Times.Once);

        Assert.That(nextInvoked, Is.True);
        Assert.That(context.Aborted, Is.False);
        Assert.That(context.State.ReceivedMessage, Is.SameAs(receivedMessage));
        Assert.That(context.State.ReceivedTransport, Is.SameAs(workTransport.Object));

        workTransport.VerifyNoOtherCalls();
    }
}
