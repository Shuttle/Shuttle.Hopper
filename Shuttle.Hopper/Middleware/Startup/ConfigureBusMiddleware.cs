using Shuttle.Contract;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shuttle.Middleware;
using Shuttle.Threading;

namespace Shuttle.Hopper;

public interface IConfigureBusMiddleware : IMiddleware<StartupState>;

/// <summary>
///     Ensures that each additional inbox has been registered, and configures the bus (transports).
/// </summary>
public class ConfigureBusMiddleware(IOptions<HopperOptions> hopperOptions, IBusConfiguration busConfiguration, IServiceProviderIsKeyedService serviceProviderIsKeyedService)
    : IConfigureBusMiddleware
{
    private readonly IBusConfiguration _busConfiguration = Guard.AgainstNull(busConfiguration);
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);
    private readonly IServiceProviderIsKeyedService _serviceProviderIsKeyedService = Guard.AgainstNull(serviceProviderIsKeyedService);

    public async Task InvokeAsync(IMiddlewareContext<StartupState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        foreach (var name in _hopperOptions.AdditionalInboxes.Keys)
        {
            Guard.Against<InvalidOperationException>(!_serviceProviderIsKeyedService.IsKeyedService(typeof(IProcessor), InboxProcessor.GetServiceKey(name)), string.Format(Resources.AdditionalInboxNotRegisteredException, name));
        }

        await _busConfiguration.ConfigureAsync(cancellationToken).ConfigureAwait(false);

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }
}
