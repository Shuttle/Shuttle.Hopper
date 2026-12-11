using Moq;
using Shuttle.Middleware;

namespace Shuttle.Hopper.Tests;

/// <summary>
///     A settable state that satisfies every middleware state capability that is read by the inbox and outbox middleware;
///     middleware that records values in the state is tested against the concrete state classes instead.
/// </summary>
public class TestInboxMessageState : IInboxMessageState
{
    public ITransport WorkTransport { get; set; } = null!;
    public ITransport? ErrorTransport { get; set; }
    public ITransport? DeferredTransport { get; set; }
    public IDeferredMessageProcessorContext? DeferredMessageProcessorContext { get; set; }
    public IReadOnlyList<TimeSpan> DurationToIgnoreOnFailure { get; set; } = HopperOptions.DefaultIgnoreOnFailureDurations.ToList().AsReadOnly();
    public int MaximumFailureCount { get; set; } = 5;
    public ReceivedMessage? ReceivedMessage { get; set; }
    public ITransport? ReceivedTransport { get; set; }
    public TransportMessage? TransportMessage { get; set; }
    public object? Message { get; set; }
    public bool MessageHandlerInvoked { get; set; }
}

public static class MiddlewareFixture
{
    public static IMiddlewareContext<TState> CreateContext<TState>(TState state, IServiceProvider? serviceProvider = null) where TState : class
    {
        return new MiddlewareContext<TState>(typeof(TState), state, serviceProvider ?? new Mock<IServiceProvider>().Object);
    }

    public static InboxMessageState CreateInboxMessageState(ITransport workTransport, ITransport? errorTransport = null)
    {
        var inboxConfiguration = new Mock<IInboxConfiguration>();

        inboxConfiguration.Setup(m => m.WorkTransport).Returns(workTransport);
        inboxConfiguration.Setup(m => m.ErrorTransport).Returns(errorTransport);

        return new(inboxConfiguration.Object, new());
    }

    public static DeferredMessageState CreateDeferredMessageState(ITransport workTransport, ITransport deferredTransport, IEnumerable<ITransport>? additionalInboxWorkTransports = null)
    {
        var inboxConfiguration = new Mock<IInboxConfiguration>();

        inboxConfiguration.Setup(m => m.WorkTransport).Returns(workTransport);
        inboxConfiguration.Setup(m => m.ErrorTransport).Returns(new Mock<ITransport>().Object);
        inboxConfiguration.Setup(m => m.DeferredTransport).Returns(deferredTransport);

        return new(inboxConfiguration.Object, additionalInboxWorkTransports ?? []);
    }

    extension<TState>(IMiddleware<TState> middleware) where TState : class
    {
        /// <summary>
        ///     Invokes the middleware with a terminal `next` delegate, optionally followed by the given `next` delegate,
        ///     and returns whether the middleware called `next`.
        /// </summary>
        public async Task<bool> ExecuteAsync(IMiddlewareContext<TState> context, MiddlewareDelegate? next = null, CancellationToken cancellationToken = default)
        {
            var nextInvoked = false;

            await middleware.InvokeAsync(context, async token =>
            {
                nextInvoked = true;

                if (next != null)
                {
                    await next(token).ConfigureAwait(false);
                }
            }, cancellationToken).ConfigureAwait(false);

            return nextInvoked;
        }
    }
}
