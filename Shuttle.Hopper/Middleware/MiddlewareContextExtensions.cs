using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public static class MiddlewareContextExtensions
{
    extension(IMiddlewareContext context)
    {
        /// <summary>
        ///     Returns the `TransportMessage` of the invocation when its state is an `ITransportMessageState`.
        /// </summary>
        public TransportMessage? GetTransportMessage()
        {
            return (Guard.AgainstNull(context).State as ITransportMessageState)?.TransportMessage;
        }
    }
}
