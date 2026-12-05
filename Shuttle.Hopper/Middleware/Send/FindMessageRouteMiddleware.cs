using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface IFindMessageRouteMiddleware : IMiddleware<ITransportMessageState>;

/// <summary>
///     Sets the recipient of a transport message that does not have one from the message routes.
/// </summary>
public class FindMessageRouteMiddleware(IMessageRouteProvider messageRouteProvider) : IFindMessageRouteMiddleware
{
    private readonly IMessageRouteProvider _messageRouteProvider = Guard.AgainstNull(messageRouteProvider);

    public async Task InvokeAsync(IMiddlewareContext<ITransportMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        var transportMessage = Guard.AgainstNull(Guard.AgainstNull(context).State.TransportMessage);

        if (string.IsNullOrEmpty(transportMessage.RecipientInboxWorkTransportUri))
        {
            var routeUris = (await _messageRouteProvider.GetRouteUrisAsync(transportMessage.MessageType, cancellationToken).ConfigureAwait(false)).ToList();

            if (routeUris.Count == 0)
            {
                throw new SendMessageException(string.Format(Resources.MessageRouteNotFound, transportMessage.MessageType));
            }

            if (routeUris.Count > 1)
            {
                throw new SendMessageException(string.Format(Resources.MessageRoutedToMoreThanOneEndpoint, transportMessage.MessageType, string.Join(",", routeUris)));
            }

            transportMessage.RecipientInboxWorkTransportUri = routeUris[0];
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
