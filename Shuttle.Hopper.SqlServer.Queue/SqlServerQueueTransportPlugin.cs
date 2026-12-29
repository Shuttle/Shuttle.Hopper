using Microsoft.Extensions.Configuration;
using Shuttle.Contract;
using Shuttle.Hopper;
using Shuttle.Hopper.SqlServer.Queue;

[assembly: TransportPlugin(typeof(SqlServerQueueTransportPlugin))]

namespace Shuttle.Hopper.SqlServer.Queue;

public class SqlServerQueueTransportPlugin : ITransportPlugin
{
    public string Scheme => "sqlserver";

    public void Configure(HopperBuilder hopperBuilder, IConfiguration options)
    {
        Guard.AgainstNull(options);

        Guard.AgainstNull(hopperBuilder).UseSqlServerQueue(builder =>
        {
            foreach (var section in options.GetChildren())
            {
                builder.Configure(section.Key, sqlServerQueueOptions => section.Bind(sqlServerQueueOptions));
            }
        });
    }
}
