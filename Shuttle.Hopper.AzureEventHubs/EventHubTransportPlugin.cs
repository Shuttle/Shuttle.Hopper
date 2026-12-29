using Azure.Messaging.EventHubs.Consumer;
using Microsoft.Extensions.Configuration;
using Shuttle.Contract;
using Shuttle.Hopper;
using Shuttle.Hopper.AzureEventHubs;

[assembly: TransportPlugin(typeof(EventHubTransportPlugin))]

namespace Shuttle.Hopper.AzureEventHubs;

public class EventHubTransportPlugin : ITransportPlugin
{
    public string Scheme => "azureeh";

    public void Configure(HopperBuilder hopperBuilder, IConfiguration options)
    {
        Guard.AgainstNull(options);

        Guard.AgainstNull(hopperBuilder).UseAzureEventHubs(builder =>
        {
            foreach (var section in options.GetChildren())
            {
                builder.Configure(section.Key, eventHubOptions =>
                {
                    section.Bind(eventHubOptions);

                    eventHubOptions.DefaultStartingPosition = GetStartingPosition(section);
                });
            }
        });
    }

    // `EventPosition` has no conversion from a string and can therefore not be bound.
    private static EventPosition GetStartingPosition(IConfiguration section)
    {
        var value = section[nameof(EventHubOptions.DefaultStartingPosition)];

        return value?.Trim().ToLowerInvariant() switch
        {
            null or "" or "latest" => EventPosition.Latest,
            "earliest" => EventPosition.Earliest,
            _ => throw new InvalidOperationException(string.Format(Resources.InvalidStartingPositionException, value))
        };
    }
}
