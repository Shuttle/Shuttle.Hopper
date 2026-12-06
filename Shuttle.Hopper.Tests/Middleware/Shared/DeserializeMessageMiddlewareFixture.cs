using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Shuttle.Serialization;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class DeserializeMessageMiddlewareFixture
{
    [Test]
    public async Task Should_throw_exception_on_invariant_failure_async()
    {
        var serializer = new Mock<ISerializer>();
        var middleware = new DeserializeMessageMiddleware(Options.Create(new HopperOptions()), serializer.Object);

        var exception = (await Assert.ThrowsAsync<ArgumentNullException>(() => middleware.ExecuteAsync(MiddlewareFixture.CreateContext(MiddlewareFixture.CreateInboxMessageState(new Mock<ITransport>().Object)))))!;

        Assert.That(exception.Message, Contains.Substring(nameof(IInboxMessageState.TransportMessage)));

        serializer.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_deserialize_message_async()
    {
        var serializer = new Mock<ISerializer>();
        var middleware = new DeserializeMessageMiddleware(Options.Create(new HopperOptions()), serializer.Object);
        var message = new object();

        serializer.Setup(m => m.DeserializeAsync(typeof(TransportMessage), It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync(message);

        var state = MiddlewareFixture.CreateInboxMessageState(new Mock<ITransport>().Object);

        state.TransportMessageDeserialized(new()
        {
            AssemblyQualifiedName = typeof(TransportMessage).AssemblyQualifiedName!,
            Message = []
        });

        var context = MiddlewareFixture.CreateContext(state);

        var nextInvoked = await middleware.ExecuteAsync(context);

        serializer.Verify(m => m.DeserializeAsync(typeof(TransportMessage), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(nextInvoked, Is.True);
        Assert.That(context.State.Message, Is.SameAs(message));

        serializer.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_move_message_to_error_transport_on_exception_async()
    {
        var serializer = new Mock<ISerializer>();
        var workTransport = new Mock<ITransport>();
        var errorTransport = new Mock<ITransport>();
        var messageDeserializationExceptionCount = 0;

        var hopperOptions = new HopperOptions();

        hopperOptions.MessageDeserializationException += async (_, _) =>
        {
            messageDeserializationExceptionCount++;

            await Task.CompletedTask;
        };

        var middleware = new DeserializeMessageMiddleware(Options.Create(hopperOptions), serializer.Object);

        var transportMessageType = typeof(TransportMessage);
        var receivedMessage = new ReceivedMessage(Stream.Null, Guid.NewGuid());

        var state = MiddlewareFixture.CreateInboxMessageState(workTransport.Object, errorTransport.Object);

        state.MessageReceived(receivedMessage, workTransport.Object);
        state.TransportMessageDeserialized(new()
        {
            AssemblyQualifiedName = transportMessageType.AssemblyQualifiedName!,
            Message = []
        });

        var context = MiddlewareFixture.CreateContext(state);

        serializer.Setup(m => m.DeserializeAsync(transportMessageType, It.IsAny<Stream>(), It.IsAny<CancellationToken>())).Throws<Exception>();

        workTransport.Setup(m => m.Type).Returns(TransportType.Queue);

        var nextInvoked = await middleware.ExecuteAsync(context);

        serializer.Verify(m => m.DeserializeAsync(typeof(TransportMessage), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Once);
        serializer.Verify(m => m.SerializeAsync(It.IsAny<object>(), It.IsAny<CancellationToken>()), Times.Once);
        errorTransport.Verify(m => m.SendAsync(It.IsAny<Stream>(), context, It.IsAny<CancellationToken>()), Times.Once);
        workTransport.Verify(m => m.AcknowledgeAsync(receivedMessage.AcknowledgementToken, context, It.IsAny<CancellationToken>()), Times.Once);

        workTransport.Verify(m => m.Type, Times.Once);

        Assert.That(nextInvoked, Is.False);
        Assert.That(context.Aborted, Is.True);
        Assert.That(messageDeserializationExceptionCount, Is.EqualTo(1));

        serializer.VerifyNoOtherCalls();
        errorTransport.VerifyNoOtherCalls();
        workTransport.VerifyNoOtherCalls();
    }
}
