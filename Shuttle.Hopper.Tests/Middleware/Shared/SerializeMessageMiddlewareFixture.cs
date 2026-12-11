using Moq;
using NUnit.Framework;
using Shuttle.Serialization;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class SerializeMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_serialize_message_async()
    {
        var serializer = new Mock<ISerializer>();
        var simpleCommand = new SimpleCommand();
        var transportMessage = new TransportMessage();
        var stream = new MemoryStream([1, 2, 3]);

        var state = new TransportMessageState(simpleCommand);

        state.TransportMessageAssembled(transportMessage);

        var context = MiddlewareFixture.CreateContext(state);

        serializer.Setup(m => m.SerializeAsync(simpleCommand, It.IsAny<CancellationToken>())).Returns(Task.FromResult((Stream)stream));

        var nextInvoked = await new SerializeMessageMiddleware(serializer.Object).ExecuteAsync(context);

        serializer.Verify(m => m.SerializeAsync(simpleCommand, It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(nextInvoked, Is.True);
        Assert.That(transportMessage.Message, Is.EqualTo(new byte[] { 1, 2, 3 }));

        serializer.VerifyNoOtherCalls();
    }
}
