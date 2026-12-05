using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper;

public interface ICreatePhysicalTransportsMiddleware : IMiddleware<StartupState>;

/// <summary>
///     Creates the physical transports when `HopperOptions.CreatePhysicalTransports` is `true`.
/// </summary>
public class CreatePhysicalTransportsMiddleware(IOptions<HopperOptions> hopperOptions, IBusConfiguration busConfiguration) : ICreatePhysicalTransportsMiddleware
{
    private readonly IBusConfiguration _busConfiguration = Guard.AgainstNull(busConfiguration);
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);

    public async Task InvokeAsync(IMiddlewareContext<StartupState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        if (_hopperOptions.CreatePhysicalTransports)
        {
            Guard.Against<InvalidOperationException>(_busConfiguration.HasInbox() && _busConfiguration.Inbox!.WorkTransport == null && _hopperOptions.Inbox.WorkTransportUri == null, string.Format(Resources.RequiredTransportUriMissingException, "Inbox.WorkTransportUri"));
            Guard.Against<InvalidOperationException>(_busConfiguration.HasOutbox() && _busConfiguration.Outbox!.WorkTransport == null && _hopperOptions.Outbox.WorkTransportUri == null, string.Format(Resources.RequiredTransportUriMissingException, "Outbox.WorkTransportUri"));

            await _busConfiguration.CreatePhysicalTransportsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
