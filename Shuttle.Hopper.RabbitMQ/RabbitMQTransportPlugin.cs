using Microsoft.Extensions.Configuration;
using Shuttle.Contract;
using Shuttle.Hopper;
using Shuttle.Hopper.RabbitMQ;

[assembly: TransportPlugin(typeof(RabbitMQTransportPlugin))]

namespace Shuttle.Hopper.RabbitMQ;

public class RabbitMQTransportPlugin : ITransportPlugin
{
    public string Scheme => "rabbitmq";

    public void Configure(HopperBuilder hopperBuilder, IConfiguration options)
    {
        Guard.AgainstNull(options);

        Guard.AgainstNull(hopperBuilder).UseRabbitMQ(builder =>
        {
            foreach (var section in options.GetChildren())
            {
                builder.Configure(section.Key, rabbitMQOptions => section.Bind(rabbitMQOptions));
            }
        });
    }
}
