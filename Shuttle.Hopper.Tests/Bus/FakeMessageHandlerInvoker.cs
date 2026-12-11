using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.Tests;

public class FakeMessageHandlerInvoker : IMessageHandlerInvoker
{
    private readonly Dictionary<string, int> _invokeCounts = new();

    public async ValueTask<bool> InvokeAsync(IMiddlewareContext<IInboxMessageState> context, CancellationToken cancellationToken = default)
    {
        var transportMessage = Guard.AgainstNull(context.State.TransportMessage);
        var messageType = transportMessage.MessageType;

        _invokeCounts.TryGetValue(messageType, out var count);
        _invokeCounts[messageType] = count + 1;

        return await ValueTask.FromResult(true).ConfigureAwait(false);
    }

    public int GetInvokeCount(string messageType)
    {
        _invokeCounts.TryGetValue(messageType, out var count);

        return count;
    }
}