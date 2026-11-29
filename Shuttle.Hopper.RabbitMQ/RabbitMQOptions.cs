using RabbitMQ.Client;
using Shuttle.Contract;

namespace Shuttle.Hopper.RabbitMQ;

public class RabbitMQOptions
{
    public const string SectionName = "Shuttle:Hopper:RabbitMQ";
    public TimeSpan ConnectionCloseTimeout { get; set; } = TimeSpan.FromSeconds(1);
    public bool Durable { get; set; } = true;
    public string Host { get; set; } = string.Empty;
    public int OperationRetryCount { get; set; } = 3;
    public string Password { get; set; } = string.Empty;
    public bool Persistent { get; set; } = true;
    public int Port { get; set; } = -1;
    public ushort PrefetchCount { get; set; } = 25;
    public int Priority { get; set; }
    public TimeSpan QueueTimeout { get; set; } = TimeSpan.FromSeconds(1);

    public TimeSpan RequestedHeartbeat { get; set; } = TimeSpan.FromSeconds(30);
    public string Username { get; set; } = string.Empty;
    public string VirtualHost { get; set; } = "/";

    public ConnectionFactory? ConnectionFactory { get; set; }
}