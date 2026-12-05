using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class SendOutboxMessageMiddlewareFixture
{
    [Test]
    public async Task Should_throw_exception_on_invariant_failure_async()
    {
        var transportService = new Mock<ITransportService>();
        var middleware = new SendOutboxMessageMiddleware(transportService.Object);
        var state = new TestInboxMessageState();
        var context = MiddlewareFixture.CreateContext(state);

        var exception = (await Assert.CatchAsync<ArgumentException>(() => middleware.ExecuteAsync(context)))!;

        Assert.That(exception.Message, Contains.Substring(nameof(IReceivedMessageState.TransportMessage)));

        state.TransportMessage = new();

        exception = (await Assert.CatchAsync<ArgumentException>(() => middleware.ExecuteAsync(context)))!;

        Assert.That(exception.Message, Contains.Substring(nameof(IReceivedMessageState.ReceivedMessage)));

        state.ReceivedMessage = new(Stream.Null, Guid.NewGuid());

        exception = (await Assert.CatchAsync<ArgumentException>(() => middleware.ExecuteAsync(context)))!;

        Assert.That(exception.Message, Contains.Substring(nameof(TransportMessage.RecipientInboxWorkTransportUri)));

        transportService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_send_to_recipient_transport_async()
    {
        var transportService = new Mock<ITransportService>();
        var recipientTransport = new Mock<ITransport>();

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            TransportMessage = new() { RecipientInboxWorkTransportUri = "transport://host/somewhere" },
            ReceivedMessage = new(Stream.Null, Guid.NewGuid())
        });

        transportService.Setup(m => m.GetAsync(It.IsAny<Uri>(), It.IsAny<CancellationToken>())).ReturnsAsync(recipientTransport.Object);

        Assert.That(await new SendOutboxMessageMiddleware(transportService.Object).ExecuteAsync(context), Is.True);

        recipientTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);

        transportService.Verify(m => m.GetAsync(It.IsAny<Uri>(), It.IsAny<CancellationToken>()), Times.Once);

        transportService.VerifyNoOtherCalls();
        recipientTransport.VerifyNoOtherCalls();
    }
}
