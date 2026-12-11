using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class SendTransportMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_send_message_to_outbox_async()
    {
        var busConfiguration = new Mock<IBusConfiguration>();
        var transportService = new Mock<ITransportService>();
        var outboxConfiguration = new Mock<IOutboxConfiguration>();
        var recipientTransport = new Mock<ITransport>();
        var outboxTransport = new Mock<ITransport>();

        outboxConfiguration.Setup(m => m.WorkTransport).Returns(outboxTransport.Object);
        busConfiguration.Setup(m => m.Outbox).Returns(outboxConfiguration.Object);

        var context = MiddlewareFixture.CreateContext(new DispatchTransportMessageState(new() { RecipientInboxWorkTransportUri = "transport://recipient/work-transport" })
        {
            TransportMessageStream = Stream.Null
        });

        Assert.That(await new SendTransportMessageMiddleware(busConfiguration.Object, transportService.Object).ExecuteAsync(context), Is.True);

        outboxTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);

        transportService.VerifyNoOtherCalls();
        recipientTransport.VerifyNoOtherCalls();
        outboxTransport.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_send_message_to_recipient_async()
    {
        var busConfiguration = new Mock<IBusConfiguration>();
        var transportService = new Mock<ITransportService>();
        var recipientTransport = new Mock<ITransport>();
        var outboxTransport = new Mock<ITransport>();

        transportService.Setup(m => m.GetAsync(It.IsAny<Uri>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => recipientTransport.Object);

        var context = MiddlewareFixture.CreateContext(new DispatchTransportMessageState(new() { RecipientInboxWorkTransportUri = "transport://recipient/work-transport" })
        {
            TransportMessageStream = Stream.Null
        });

        Assert.That(await new SendTransportMessageMiddleware(busConfiguration.Object, transportService.Object).ExecuteAsync(context), Is.True);

        transportService.Verify(m => m.GetAsync(It.IsAny<Uri>(), It.IsAny<CancellationToken>()), Times.Once);
        recipientTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);

        transportService.VerifyNoOtherCalls();
        recipientTransport.VerifyNoOtherCalls();
        outboxTransport.VerifyNoOtherCalls();
    }
}
