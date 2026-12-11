using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class AcknowledgeMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_acknowledge_message_async()
    {
        var workTransport = new Mock<ITransport>();
        var receivedMessage = new ReceivedMessage(new Mock<Stream>().Object, Guid.NewGuid());

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            WorkTransport = workTransport.Object,
            ReceivedMessage = receivedMessage
        });

        var nextInvoked = await new AcknowledgeMessageMiddleware().ExecuteAsync(context);

        workTransport.Verify(m => m.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(nextInvoked, Is.True);

        workTransport.VerifyNoOtherCalls();
    }
}
