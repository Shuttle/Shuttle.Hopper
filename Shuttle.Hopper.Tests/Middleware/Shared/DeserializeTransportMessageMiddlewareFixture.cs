using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Shuttle.Platform;
using Shuttle.Serialization;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class DeserializeTransportMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_acknowledge_message_when_corrupt_message_is_received_async()
    {
        var workTransport = new Mock<ITransport>();
        var serializer = new Mock<ISerializer>();
        var processService = new Mock<IProcessService>();
        var process = new Mock<IProcess>();

        serializer.Setup(m => m.DeserializeAsync(It.IsAny<Type>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>())).Throws<Exception>();
        processService.Setup(m => m.GetCurrentProcess()).Returns(process.Object);

        var middleware = new DeserializeTransportMessageMiddleware(
            Options.Create(new HopperOptions { RemoveCorruptMessages = true }),
            serializer.Object,
            new Mock<IEnvironmentService>().Object,
            processService.Object);

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            WorkTransport = workTransport.Object,
            ErrorTransport = new Mock<ITransport>().Object,
            ReceivedMessage = new(Stream.Null, Guid.NewGuid())
        });

        var nextInvoked = await middleware.ExecuteAsync(context);

        process.Verify(m => m.Kill(), Times.Never);

        workTransport.Verify(m => m.AcknowledgeAsync(It.IsAny<object>(), context, It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(nextInvoked, Is.False);
        Assert.That(context.Aborted, Is.True);
    }

    [Test]
    public async Task Should_be_able_to_kill_process_when_corrupt_message_is_received_async()
    {
        var workTransport = new Mock<ITransport>();
        var serializer = new Mock<ISerializer>();
        var processService = new Mock<IProcessService>();
        var process = new Mock<IProcess>();

        serializer.Setup(m => m.DeserializeAsync(It.IsAny<Type>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>())).Throws<Exception>();
        processService.Setup(m => m.GetCurrentProcess()).Returns(process.Object);

        var middleware = new DeserializeTransportMessageMiddleware(
            Options.Create(new HopperOptions { RemoveCorruptMessages = false }),
            serializer.Object,
            new Mock<IEnvironmentService>().Object,
            processService.Object);

        var context = MiddlewareFixture.CreateContext(new TestInboxMessageState
        {
            WorkTransport = workTransport.Object,
            ErrorTransport = new Mock<ITransport>().Object,
            ReceivedMessage = new(Stream.Null, Guid.NewGuid())
        });

        // The exception is rethrown so that the failure middleware releases the message.
        await Assert.ThrowsAsync<Exception>(() => middleware.ExecuteAsync(context));

        serializer.Verify(m => m.DeserializeAsync(It.IsAny<Type>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Exactly(2));

        process.Verify(m => m.Kill(), Times.Once);

        workTransport.VerifyNoOtherCalls();
        serializer.VerifyNoOtherCalls();
    }
}
