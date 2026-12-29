using Microsoft.Extensions.Configuration;
using Shuttle.Contract;
using Shuttle.Hopper;
using Shuttle.Hopper.AzureStorageQueues;

[assembly: TransportPlugin(typeof(AzureStorageQueueTransportPlugin))]

namespace Shuttle.Hopper.AzureStorageQueues;

public class AzureStorageQueueTransportPlugin : ITransportPlugin
{
    public string Scheme => "azuresq";

    public void Configure(HopperBuilder hopperBuilder, IConfiguration options)
    {
        Guard.AgainstNull(options);

        Guard.AgainstNull(hopperBuilder).UseAzureStorageQueues(builder =>
        {
            foreach (var section in options.GetChildren())
            {
                builder.Configure(section.Key, azureStorageQueueOptions => section.Bind(azureStorageQueueOptions));
            }
        });
    }
}
