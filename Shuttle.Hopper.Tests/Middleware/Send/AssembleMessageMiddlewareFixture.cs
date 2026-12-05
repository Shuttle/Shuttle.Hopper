using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class AssembleMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_assemble_transport_message_using_received_transport_message_async()
    {
        var busConfiguration = new Mock<IBusConfiguration>();
        var middleware = new AssembleMessageMiddleware(Options.Create(new HopperOptions()), busConfiguration.Object, new DefaultIdentityProvider(Options.Create(new HopperOptions())));

        var transportMessageReceived = new TransportMessage
        {
            CorrelationId = Guid.NewGuid().ToString(),
            Headers =
            [
                new()
                {
                    Key = "key-one",
                    Value = "value-one"
                }
            ]
        };

        var context = MiddlewareFixture.CreateContext(new TransportMessageState(new SimpleCommand(), builder =>
        {
            builder.Headers.Add(new()
            {
                Key = "key-two",
                Value = "value-two"
            });
        }, transportMessageReceived));

        Assert.That(await middleware.ExecuteAsync(context), Is.True);

        var transportMessage = context.State.TransportMessage;

        Assert.That(transportMessage, Is.Not.Null);
        Assert.That(transportMessage!.Headers.Count, Is.EqualTo(2));
        Assert.That(transportMessage.Headers.Contains("key-one"), Is.True);
        Assert.That(transportMessage.Headers.Contains("key-two"), Is.True);
        Assert.That(transportMessage.Headers.Contains("key-three"), Is.False);
        Assert.That(transportMessage.MessageReceivedId, Is.EqualTo(transportMessageReceived.MessageId));
        Assert.That(transportMessage.CorrelationId, Is.EqualTo(transportMessageReceived.CorrelationId));
    }
}
