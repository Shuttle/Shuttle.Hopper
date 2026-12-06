using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Shuttle.Middleware;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class ProcessDeferredMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_process_a_deferred_message_when_ready_async()
    {
        var middleware = new ProcessDeferredMessageMiddleware(Options.Create(new HopperOptions()));

        var workTransport = new Mock<ITransport>();
        var deferredTransport = new Mock<ITransport>();

        var transportMessage = new TransportMessage
        {
            IgnoreUntil = DateTimeOffset.Now.AddMilliseconds(200)
        };

        var receivedMessage = new ReceivedMessage(new MemoryStream(), Guid.NewGuid());

        var context = CreateContext(workTransport, deferredTransport, receivedMessage, transportMessage);

        Assert.That(await middleware.ExecuteAsync(context), Is.True);
        Assert.That(context.State.DeferredMessageReturned, Is.False);

        deferredTransport.Verify(m => m.ReleaseAsync(It.IsAny<object>(), context, It.IsAny<CancellationToken>()), Times.Once);

        deferredTransport.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();

        // Comfortably beyond the `IgnoreUntil` above; waiting for exactly the ignore duration is a coin flip given the
        // resolution of the system timer.
        await Task.Delay(TimeSpan.FromMilliseconds(500));

        workTransport = new();
        deferredTransport = new();

        context = CreateContext(workTransport, deferredTransport, receivedMessage, transportMessage);

        Assert.That(await middleware.ExecuteAsync(context), Is.True);
        Assert.That(context.State.DeferredMessageReturned, Is.True);

        deferredTransport.Verify(m => m.AcknowledgeAsync(It.IsAny<object>(), context, It.IsAny<CancellationToken>()), Times.Once);
        workTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);

        deferredTransport.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_return_a_deferred_message_to_the_additional_inbox_addressed_by_the_recipient_uri()
    {
        const string priorityUri = "memory://memory/work-priority";

        var workTransport = new Mock<ITransport>();
        var deferredTransport = new Mock<ITransport>();
        var priorityTransport = new Mock<ITransport>();

        priorityTransport.Setup(m => m.Uri).Returns(new TransportUri(priorityUri));

        var context = await ExecuteReadyDeferredMessageAsync(workTransport, deferredTransport, [priorityTransport.Object], priorityUri);

        Assert.That(context.State.DeferredMessageReturned, Is.True);

        priorityTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);
        deferredTransport.Verify(m => m.AcknowledgeAsync(It.IsAny<object>(), context, It.IsAny<CancellationToken>()), Times.Once);

        workTransport.VerifyNoOtherCalls();
    }

    [TestCase("")]
    [TestCase("memory://memory/work-unknown")]
    public async Task Should_return_a_deferred_message_to_the_work_transport_when_the_recipient_is_not_an_additional_inbox(string recipientUri)
    {
        var workTransport = new Mock<ITransport>();
        var deferredTransport = new Mock<ITransport>();
        var priorityTransport = new Mock<ITransport>();

        priorityTransport.Setup(m => m.Uri).Returns(new TransportUri("memory://memory/work-priority"));

        var context = await ExecuteReadyDeferredMessageAsync(workTransport, deferredTransport, [priorityTransport.Object], recipientUri);

        Assert.That(context.State.DeferredMessageReturned, Is.True);

        workTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);
        priorityTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), It.IsAny<IMiddlewareContext>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static IMiddlewareContext<DeferredMessageState> CreateContext(Mock<ITransport> workTransport, Mock<ITransport> deferredTransport, ReceivedMessage receivedMessage, TransportMessage transportMessage, List<ITransport>? additionalInboxWorkTransports = null)
    {
        var state = MiddlewareFixture.CreateDeferredMessageState(workTransport.Object, deferredTransport.Object, additionalInboxWorkTransports);

        state.MessageReceived(receivedMessage, deferredTransport.Object);
        state.TransportMessageDeserialized(transportMessage);

        return MiddlewareFixture.CreateContext(state);
    }

    private static async Task<IMiddlewareContext<DeferredMessageState>> ExecuteReadyDeferredMessageAsync(Mock<ITransport> workTransport, Mock<ITransport> deferredTransport, List<ITransport> additionalInboxWorkTransports, string recipientUri)
    {
        var context = CreateContext(workTransport, deferredTransport, new(new MemoryStream(), Guid.NewGuid()), new()
        {
            RecipientInboxWorkTransportUri = recipientUri,
            IgnoreUntil = DateTimeOffset.UtcNow.AddSeconds(-1)
        }, additionalInboxWorkTransports);

        await new ProcessDeferredMessageMiddleware(Options.Create(new HopperOptions())).ExecuteAsync(context);

        return context;
    }
}
