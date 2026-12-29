using Microsoft.Extensions.Configuration;
using Shuttle.Contract;
using Shuttle.Hopper;
using Shuttle.Hopper.Kafka;

[assembly: TransportPlugin(typeof(KafkaTransportPlugin))]

namespace Shuttle.Hopper.Kafka;

public class KafkaTransportPlugin : ITransportPlugin
{
    public string Scheme => "kafka";

    public void Configure(HopperBuilder hopperBuilder, IConfiguration options)
    {
        Guard.AgainstNull(options);

        Guard.AgainstNull(hopperBuilder).UseKafka(builder =>
        {
            foreach (var section in options.GetChildren())
            {
                builder.Configure(section.Key, kafkaOptions => section.Bind(kafkaOptions));
            }
        });
    }
}
