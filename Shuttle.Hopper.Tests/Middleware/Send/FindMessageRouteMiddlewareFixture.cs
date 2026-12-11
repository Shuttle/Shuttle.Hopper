using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class FindMessageRouteMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_skip_when_there_is_already_a_recipient_async()
    {
        var messageRouteProvider = new Mock<IMessageRouteProvider>();

        var context = MiddlewareFixture.CreateContext(new DispatchTransportMessageState(new() { RecipientInboxWorkTransportUri = "recipient-uri" }));

        Assert.That(await new FindMessageRouteMiddleware(messageRouteProvider.Object).ExecuteAsync(context), Is.True);

        messageRouteProvider.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_throw_exception_when_no_route_found_async()
    {
        var messageRouteProvider = new Mock<IMessageRouteProvider>();
        const string messageType = "message-type";

        messageRouteProvider.Setup(m => m.GetRouteUrisAsync(messageType, It.IsAny<CancellationToken>())).Returns(Task.FromResult(Enumerable.Empty<string>()));

        var context = MiddlewareFixture.CreateContext(new DispatchTransportMessageState(new() { MessageType = messageType }));

        var exception = (await Assert.ThrowsAsync<SendMessageException>(() => new FindMessageRouteMiddleware(messageRouteProvider.Object).ExecuteAsync(context)))!;

        messageRouteProvider.Verify(m => m.GetRouteUrisAsync(messageType, It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(exception.Message, Contains.Substring("No route could be found"));

        messageRouteProvider.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_throw_exception_when_multiple_routes_found_async()
    {
        var messageRouteProvider = new Mock<IMessageRouteProvider>();
        const string messageType = "message-type";
        var routes = new List<string> { "route-a", "route-b" };

        messageRouteProvider.Setup(m => m.GetRouteUrisAsync(messageType, It.IsAny<CancellationToken>())).Returns(Task.FromResult(routes.AsEnumerable()));

        var context = MiddlewareFixture.CreateContext(new DispatchTransportMessageState(new() { MessageType = messageType }));

        var exception = (await Assert.ThrowsAsync<SendMessageException>(() => new FindMessageRouteMiddleware(messageRouteProvider.Object).ExecuteAsync(context)))!;

        messageRouteProvider.Verify(m => m.GetRouteUrisAsync(messageType, It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(exception.Message, Contains.Substring("has been routed to more than one endpoint"));

        messageRouteProvider.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Should_be_able_to_route_to_single_endpoint_async()
    {
        var messageRouteProvider = new Mock<IMessageRouteProvider>();
        const string messageType = "message-type";
        var routes = new List<string> { "route-a" };

        messageRouteProvider.Setup(m => m.GetRouteUrisAsync(messageType, It.IsAny<CancellationToken>())).Returns(Task.FromResult(routes.AsEnumerable()));

        var transportMessage = new TransportMessage { MessageType = messageType };

        var context = MiddlewareFixture.CreateContext(new DispatchTransportMessageState(transportMessage));

        Assert.That(await new FindMessageRouteMiddleware(messageRouteProvider.Object).ExecuteAsync(context), Is.True);

        messageRouteProvider.Verify(m => m.GetRouteUrisAsync(messageType, It.IsAny<CancellationToken>()), Times.Once);

        Assert.That(transportMessage.RecipientInboxWorkTransportUri, Is.EqualTo("route-a"));

        messageRouteProvider.VerifyNoOtherCalls();
    }
}
