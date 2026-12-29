using System.Reflection;
using System.Runtime.Loader;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace Shuttle.Hopper.Plugins.Tests;

/// <summary>
///     Ensures that each transport can be loaded, configured and created as a plugin; no infrastructure is required.
/// </summary>
[TestFixture]
public class TransportFixture
{
    private string _root = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(AppContext.BaseDirectory, "fixtures", Guid.NewGuid().ToString("n"));
    }

    private ServiceProvider Build(string transport, Dictionary<string, string?> settings, bool useWrapper = false)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "published", transport);
        var pluginFolder = Path.Combine(_root, "plugins");
        var target = Path.Combine(pluginFolder, transport);
        var assemblyName = $"Shuttle.Hopper.{transport}";

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var path = Path.Combine(target, Path.GetRelativePath(source, file));

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(file, path);
        }

        if (useWrapper)
        {
            // The output of publishing a project, called `Wrapper`, that references the transport package.
            File.Move(Path.Combine(target, $"{assemblyName}.deps.json"), Path.Combine(target, "Wrapper.deps.json"));
            File.Copy(Path.Combine(target, $"{assemblyName}.dll"), Path.Combine(target, "Wrapper.dll"));
        }

        var settingsFolder = Directory.CreateDirectory(Path.Combine(_root, "settings")).FullName;

        File.WriteAllText(Path.Combine(settingsFolder, $"Shuttle.Hopper.{transport}.settings.json"), $$"""{ "Assembly": "{{assemblyName}}" }""");

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(item => $"Shuttle:Hopper:Transports:{transport}:Options:test:{item.Key}", item => item.Value))
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddHopper().UseTransportPlugins(configuration, options =>
        {
            options.PluginFolder = pluginFolder;
            options.SettingsFolder = Path.Combine(_root, "settings");
        });

        return services.BuildServiceProvider();
    }

    private static async Task<ITransport> CreateAsync(IServiceProvider serviceProvider)
    {
        var scheme = serviceProvider.GetRequiredService<TransportPluginRegistration>().Scheme;
        var factory = serviceProvider.GetRequiredService<ITransportFactoryService>().Get(scheme);

        Assert.That(AssemblyLoadContext.GetLoadContext(factory.GetType().Assembly), Is.Not.SameAs(AssemblyLoadContext.Default));

        return await factory.CreateAsync(new($"{scheme}://test/plugin-test"));
    }

    private static object GetOptions(IServiceProvider serviceProvider, string typeName)
    {
        var scheme = serviceProvider.GetRequiredService<TransportPluginRegistration>().Scheme;
        var type = serviceProvider.GetRequiredService<ITransportFactoryService>().Get(scheme).GetType().Assembly.GetTypes().Single(item => item.Name == typeName);
        var monitorType = typeof(IOptionsMonitor<>).MakeGenericType(type);

        try
        {
            return monitorType.GetMethod("Get")!.Invoke(serviceProvider.GetRequiredService(monitorType), ["test"])!;
        }
        catch (TargetInvocationException ex)
        {
            throw ex.InnerException!;
        }
    }

    private static object? GetValue(object instance, string path)
    {
        return path.Split('.').Aggregate((object?)instance, (current, name) => current!.GetType().GetProperty(name)!.GetValue(current));
    }

    [Test]
    public async Task Should_be_able_to_use_amazon_sqs_async()
    {
        await using var serviceProvider = Build("AmazonSqs", new()
        {
            ["AccessKey"] = "access",
            ["SecretKey"] = "secret",
            ["MaxMessages"] = "5",
            ["AmazonSqsConfig:ServiceURL"] = "http://localhost:9324",
            ["AmazonSqsConfig:AuthenticationRegion"] = "us-east-1"
        });

        using var transport = (IDisposable)await CreateAsync(serviceProvider);

        var options = GetOptions(serviceProvider, "AmazonSqsOptions");

        Assert.That(GetValue(options, "MaxMessages"), Is.EqualTo(5));
        Assert.That(GetValue(options, "AmazonSqsConfig.ServiceURL")!.ToString(), Does.StartWith("http://localhost:9324"));
        Assert.That(GetValue(options, "AmazonSqsConfig.AuthenticationRegion"), Is.EqualTo("us-east-1"));
        Assert.That(GetValue(options, "AwsCredentials")!.GetType().Name, Is.EqualTo("BasicAWSCredentials"));
    }

    [Test]
    public void Should_use_the_default_amazon_sqs_credentials_when_there_are_no_keys()
    {
        using var serviceProvider = Build("AmazonSqs", new() { ["MaxMessages"] = "5" });

        Assert.That(GetValue(GetOptions(serviceProvider, "AmazonSqsOptions"), "AwsCredentials"), Is.Null);
    }

    [TestCase(null, "Latest")]
    [TestCase("Latest", "Latest")]
    [TestCase("earliest", "Earliest")]
    public async Task Should_be_able_to_use_azure_event_hubs_async(string? startingPosition, string expected)
    {
        await using var serviceProvider = Build("AzureEventHubs", new()
        {
            ["ConnectionString"] = "Endpoint=sb://localhost;SharedAccessKeyName=name;SharedAccessKey=key;UseDevelopmentEmulator=true;",
            ["BlobStorageConnectionString"] = "UseDevelopmentStorage=true",
            ["BlobContainerName"] = "container",
            ["ProcessEvents"] = "true",
            ["ProcessorClient:PrefetchCount"] = "50",
            ["DefaultStartingPosition"] = startingPosition
        });

        Assert.That(await CreateAsync(serviceProvider), Is.Not.Null);

        var options = GetOptions(serviceProvider, "EventHubOptions");
        var position = GetValue(options, "DefaultStartingPosition")!;

        Assert.That(position, Is.EqualTo(position.GetType().GetProperty(expected)!.GetValue(null)));
        Assert.That(GetValue(options, "ProcessorClient.PrefetchCount"), Is.EqualTo(50));
    }

    [Test]
    public void Should_reject_an_invalid_azure_event_hubs_starting_position()
    {
        using var serviceProvider = Build("AzureEventHubs", new()
        {
            ["ConnectionString"] = "connection-string",
            ["DefaultStartingPosition"] = "middle"
        });

        Assert.That(() => GetOptions(serviceProvider, "EventHubOptions"), Throws.InvalidOperationException.With.Message.Contains("'middle' is not valid"));
    }

    [Test]
    public async Task Should_be_able_to_use_azure_storage_queues_async()
    {
        await using var serviceProvider = Build("AzureStorageQueues", new() { ["ConnectionString"] = "UseDevelopmentStorage=true", ["MaxMessages"] = "20" });

        using var transport = (IDisposable)await CreateAsync(serviceProvider);

        Assert.That(GetValue(GetOptions(serviceProvider, "AzureStorageQueueOptions"), "MaxMessages"), Is.EqualTo(20));
    }

    // Creating the transport loads the native `librdkafka` library. A native library that has been loaded may be reused by
    // other plugins in the same process, so each is loaded by one test only: this one uses the output of a wrapper project,
    // and that of SQL Server the output of the transport itself.
    [Test]
    public async Task Should_be_able_to_use_kafka_published_from_a_wrapper_project_async()
    {
        await using var serviceProvider = Build("Kafka", new()
        {
            ["BootstrapServers"] = "localhost:1",
            ["OperationTimeout"] = "00:00:00.025",
            ["Acks"] = "Leader",
            ["EnableIdempotence"] = "false"
        }, true);

        using var transport = (IDisposable)await CreateAsync(serviceProvider);

        Assert.That(GetValue(GetOptions(serviceProvider, "KafkaOptions"), "Acks")!.ToString(), Is.EqualTo("Leader"));
    }

    [Test]
    public async Task Should_be_able_to_use_rabbitmq_async()
    {
        await using var serviceProvider = Build("RabbitMQ", new() { ["Host"] = "localhost", ["PrefetchCount"] = "15" });

        Assert.That(await CreateAsync(serviceProvider), Is.Not.Null);
        Assert.That(GetValue(GetOptions(serviceProvider, "RabbitMQOptions"), "PrefetchCount"), Is.EqualTo(15));
    }

    // Connecting loads the native library of `Microsoft.Data.SqlClient` on Windows; a `SqlException` is only possible once it
    // has been loaded.
    [Test]
    public async Task Should_be_able_to_use_sql_server_async()
    {
        await using var serviceProvider = Build("SqlServer.Queue", new()
        {
            ["ConnectionString"] = "server=tcp:127.0.0.1,1;database=none;user id=none;password=none;Connect Timeout=1;ConnectRetryCount=0;TrustServerCertificate=true",
            ["Schema"] = "test"
        });

        var transport = await CreateAsync(serviceProvider);
        var exception = (await Assert.CatchAsync(async () => await transport.HasPendingAsync()))!;

        Assert.That(exception.GetBaseException().GetType().Name, Is.EqualTo("SqlException").Or.EqualTo("Win32Exception"), exception.ToString());
        Assert.That(exception.ToString(), Does.Contain("SqlException"));
        Assert.That(GetValue(GetOptions(serviceProvider, "SqlServerQueueOptions"), "Schema"), Is.EqualTo("test"));
    }
}
