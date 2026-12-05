using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class ReceiveDeferredMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_get_a_message_from_the_deferred_transport_when_available_async()
    {
        var deferredTransport = new Mock<ITransport>();
        var receivedMessage = new ReceivedMessage(new MemoryStream(), Guid.NewGuid());

        deferredTransport.SetupSequence(m => m.ReceiveAsync(It.IsAny<Shuttle.Middleware.IMiddlewareContext>(), CancellationToken.None))
            .Returns(Task.FromResult<ReceivedMessage?>(receivedMessage))
            .Returns(Task.FromResult<ReceivedMessage?>(null));

        var context = MiddlewareFixture.CreateContext(MiddlewareFixture.CreateDeferredMessageState(new Mock<ITransport>().Object, deferredTransport.Object));

        Assert.That(await new ReceiveDeferredMessageMiddleware().ExecuteAsync(context), Is.True);
        Assert.That(context.State.ReceivedMessage, Is.SameAs(receivedMessage));
        Assert.That(context.State.ReceivedTransport, Is.SameAs(deferredTransport.Object));
        Assert.That(context.Aborted, Is.False);

        context = MiddlewareFixture.CreateContext(MiddlewareFixture.CreateDeferredMessageState(new Mock<ITransport>().Object, deferredTransport.Object));

        Assert.That(await new ReceiveDeferredMessageMiddleware().ExecuteAsync(context), Is.False);
        Assert.That(context.State.ReceivedMessage, Is.Null);
        Assert.That(context.Aborted, Is.True);
    }
}
