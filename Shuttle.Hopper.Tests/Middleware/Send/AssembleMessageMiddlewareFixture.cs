using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Shuttle.Contract;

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

    [TestCase("priority", "null-transport://./priority-work")]
    [TestCase("PRIORITY", "null-transport://./priority-work")]
    [TestCase("missing", "null-transport://./primary-work")]
    [TestCase(null, "null-transport://./primary-work")]
    public async Task Should_be_able_to_send_to_self_using_an_optional_additional_inbox_async(string? inboxName, string expectedRecipient)
    {
        var hopperOptions = new HopperOptions();
        var busConfiguration = new Mock<IBusConfiguration>();

        busConfiguration.Setup(m => m.Inbox).Returns(new InboxConfiguration { WorkTransport = new NullTransport(hopperOptions, new("null-transport://./primary-work")) });
        busConfiguration.Setup(m => m.AdditionalInboxes).Returns(new Dictionary<string, IInboxConfiguration>(StringComparer.OrdinalIgnoreCase)
        {
            ["priority"] = new InboxConfiguration { WorkTransport = new NullTransport(hopperOptions, new("null-transport://./priority-work")) }
        });

        var middleware = new AssembleMessageMiddleware(Options.Create(hopperOptions), busConfiguration.Object, new DefaultIdentityProvider(Options.Create(hopperOptions)));

        var context = MiddlewareFixture.CreateContext(new TransportMessageState(new SimpleCommand(), builder =>
        {
            if (inboxName == null)
            {
                builder.ToSelf();
            }
            else
            {
                builder.ToSelf(inboxName);
            }
        }, null));

        Assert.That(await middleware.ExecuteAsync(context), Is.True);
        Assert.That(Guard.AgainstNull(context.State.TransportMessage).RecipientInboxWorkTransportUri, Is.EqualTo(new NullTransport(hopperOptions, new(expectedRecipient)).Uri.ToString()));
    }

    [TestCase("priority", false)]
    [TestCase("missing", true)]
    public async Task Should_log_a_warning_only_when_the_additional_inbox_to_send_to_self_is_not_found_async(string inboxName, bool expectWarning)
    {
        var hopperOptions = new HopperOptions();
        var busConfiguration = new Mock<IBusConfiguration>();
        var logger = new Mock<ILogger<AssembleMessageMiddleware>>();

        logger.Setup(m => m.IsEnabled(It.IsAny<LogLevel>())).Returns(true);

        busConfiguration.Setup(m => m.Inbox).Returns(new InboxConfiguration { WorkTransport = new NullTransport(hopperOptions, new("null-transport://./primary-work")) });
        busConfiguration.Setup(m => m.AdditionalInboxes).Returns(new Dictionary<string, IInboxConfiguration>(StringComparer.OrdinalIgnoreCase)
        {
            ["priority"] = new InboxConfiguration { WorkTransport = new NullTransport(hopperOptions, new("null-transport://./priority-work")) }
        });

        var middleware = new AssembleMessageMiddleware(Options.Create(hopperOptions), busConfiguration.Object, new DefaultIdentityProvider(Options.Create(hopperOptions)), logger.Object);

        var context = MiddlewareFixture.CreateContext(new TransportMessageState(new SimpleCommand(), builder => builder.ToSelf(inboxName), null));

        Assert.That(await middleware.ExecuteAsync(context), Is.True);

        logger.Verify(m => m.Log(
                LogLevel.Warning,
                It.Is<EventId>(eventId => eventId.Id == 1005),
                It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains($"'{inboxName}'") && state.ToString()!.Contains(typeof(SimpleCommand).FullName!)),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            expectWarning ? Times.Once() : Times.Never());
    }
}
