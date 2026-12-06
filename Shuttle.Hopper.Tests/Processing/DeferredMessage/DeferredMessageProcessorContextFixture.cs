using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class DeferredMessageProcessorContextFixture
{
    [Test]
    public async Task Should_be_able_to_handle_deferred_message_simulation_async()
    {
        var deferredMessageProcessorContext = new DeferredMessageProcessorContext(Options.Create(new HopperOptions { Inbox = new() { DeferredTransportUri = new("null://.") } }));

        // We'll assume that there are 3 messages in the deferred queue that are waiting for a second.
        var now = DateTimeOffset.UtcNow;
        var transportMessageA = new TransportMessage
        {
            IgnoreUntil = now.AddSeconds(1)
        };
        var transportMessageB = new TransportMessage
        {
            IgnoreUntil = now.AddSeconds(1)
        };
        var transportMessageC = new TransportMessage
        {
            IgnoreUntil = now.AddSeconds(1)
        };

        Assert.That(deferredMessageProcessorContext.ShouldCheckDeferredMessages, Is.True);
        Assert.That(deferredMessageProcessorContext.CheckpointMessageId, Is.EqualTo(Guid.Empty));
        Assert.That(deferredMessageProcessorContext.IgnoreUntil, Is.GreaterThan(now));

        var state = MiddlewareFixture.CreateDeferredMessageState(new Mock<ITransport>().Object, new Mock<ITransport>().Object);

        state.MessageReceived(new(Stream.Null, "ack-token"), state.DeferredTransport);
        state.TransportMessageDeserialized(transportMessageA);

        var result = await deferredMessageProcessorContext.GetResultAsync(state);

        Assert.That(result, Is.True);
        Assert.That(deferredMessageProcessorContext.ShouldCheckDeferredMessages, Is.True);
        Assert.That(deferredMessageProcessorContext.CheckpointMessageId, Is.EqualTo(transportMessageA.MessageId));
        Assert.That(deferredMessageProcessorContext.IgnoreUntil, Is.GreaterThan(now));

        state.TransportMessageDeserialized(transportMessageB);

        result = await deferredMessageProcessorContext.GetResultAsync(state);

        Assert.That(result, Is.True);
        Assert.That(deferredMessageProcessorContext.ShouldCheckDeferredMessages, Is.True);
        Assert.That(deferredMessageProcessorContext.CheckpointMessageId, Is.EqualTo(transportMessageA.MessageId));
        Assert.That(deferredMessageProcessorContext.IgnoreUntil, Is.GreaterThan(now));

        state.TransportMessageDeserialized(transportMessageC);

        result = await deferredMessageProcessorContext.GetResultAsync(state);

        Assert.That(result, Is.True);
        Assert.That(deferredMessageProcessorContext.ShouldCheckDeferredMessages, Is.True);
        Assert.That(deferredMessageProcessorContext.CheckpointMessageId, Is.EqualTo(transportMessageA.MessageId));
        Assert.That(deferredMessageProcessorContext.IgnoreUntil, Is.GreaterThan(now));

        state.TransportMessageDeserialized(transportMessageA);

        result = await deferredMessageProcessorContext.GetResultAsync(state);

        Assert.That(result, Is.True);
        Assert.That(deferredMessageProcessorContext.ShouldCheckDeferredMessages, Is.False);
        Assert.That(deferredMessageProcessorContext.CheckpointMessageId, Is.EqualTo(Guid.Empty));
        Assert.That(deferredMessageProcessorContext.IgnoreUntil, Is.GreaterThan(now));
    }

    [Test]
    public async Task Should_observe_a_message_deferred_while_a_scan_is_in_progress_async()
    {
        var resetInterval = TimeSpan.FromMinutes(1);

        var deferredMessageProcessorContext = new DeferredMessageProcessorContext(Options.Create(new HopperOptions
        {
            Inbox = new()
            {
                DeferredTransportUri = new("null://."),
                DeferredMessageProcessorResetInterval = resetInterval
            }
        }));

        var now = DateTimeOffset.UtcNow;
        var ignoreUntil = now.AddSeconds(2);

        // An inbox thread defers a message that the scan currently in progress will not observe, since it was placed
        // on the deferred transport after that scan had already passed it by.
        await deferredMessageProcessorContext.MessageDeferredAsync(ignoreUntil);

        // The scan then completes without having found anything.
        var result = await deferredMessageProcessorContext.GetResultAsync(MiddlewareFixture.CreateDeferredMessageState(new Mock<ITransport>().Object, new Mock<ITransport>().Object));

        Assert.That(result, Is.True);
        Assert.That(deferredMessageProcessorContext.NextProcessingAt, Is.LessThanOrEqualTo(ignoreUntil), $"The deferred message would only be processed at '{deferredMessageProcessorContext.NextProcessingAt:O}' rather than at '{ignoreUntil:O}', so it is delayed by up to the reset interval of '{resetInterval}'.");
        Assert.That(deferredMessageProcessorContext.ShouldCheckDeferredMessages, Is.False);
    }
}