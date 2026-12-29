using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace Shuttle.Hopper.Plugins.Tests;

[TestFixture]
public class TransportPluginFixture
{
    private const string RabbitMQAssembly = "Shuttle.Hopper.RabbitMQ";

    // Loaded plugin assemblies remain locked on Windows until the process ends, so each test uses a new folder in the
    // build output.
    private string _root = string.Empty;

    private static Version HopperVersion => typeof(ITransportPlugin).Assembly.GetName().Version!;
    private string PluginFolder => Path.Combine(_root, "plugins");
    private string SettingsFolder => Path.Combine(_root, "settings");

    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(AppContext.BaseDirectory, "fixtures", Guid.NewGuid().ToString("n"));

        Directory.CreateDirectory(PluginFolder);
        Directory.CreateDirectory(SettingsFolder);
    }

    private void AddRabbitMQ(string name = "rabbitmq")
    {
        AddPlugin(name, "RabbitMQ");
    }

    private void AddPlugin(string name, string transport)
    {
        CopyFolder(Path.Combine(AppContext.BaseDirectory, "published", transport), Path.Combine(PluginFolder, name));
    }

    private static void CopyFolder(string source, string target)
    {
        Directory.CreateDirectory(target);

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var path = Path.Combine(target, Path.GetRelativePath(source, file));

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(file, path);
        }
    }

    private void AddSettings(string name = "rabbitmq", string? assembly = RabbitMQAssembly, object? options = null)
    {
        File.WriteAllText(Path.Combine(SettingsFolder, $"Shuttle.Hopper.{name}.settings.json"), JsonSerializer.Serialize(new
        {
            Assembly = assembly,
            Options = options ?? new Dictionary<string, object> { ["local"] = new { Host = "file-host", Username = "file-user" } }
        }));
    }

    // Emits an assembly with a `TransportPlugin` attribute that refers to a type that is not a plugin.
    private void AddGeneratedPlugin(string name, string minimumHopperVersion)
    {
        var assembly = new PersistedAssemblyBuilder(new(name), typeof(object).Assembly);
        var attributeType = typeof(TransportPluginAttribute);

        assembly.DefineDynamicModule(name).DefineType("Placeholder", TypeAttributes.Public).CreateType();
        assembly.SetCustomAttribute(new(
            attributeType.GetConstructor([typeof(Type)])!, [typeof(object)],
            [attributeType.GetProperty(nameof(TransportPluginAttribute.MinimumHopperVersion))!], [minimumHopperVersion]));

        Directory.CreateDirectory(Path.Combine(PluginFolder, name));
        assembly.Save(Path.Combine(PluginFolder, name, $"{name}.dll"));

        AddSettings(name, name);
    }

    // Changes the version of `Shuttle.Hopper` that the published plugin references, as if it were built against it.
    private void SetReferencedHopperVersion(int major, int minor)
    {
        var path = Path.Combine(PluginFolder, "rabbitmq", $"{RabbitMQAssembly}.dll");
        var bytes = File.ReadAllBytes(path);

        using var peReader = new PEReader(new MemoryStream(bytes));

        var reader = peReader.GetMetadataReader();
        var handle = reader.AssemblyReferences.Single(item => reader.GetString(reader.GetAssemblyReference(item).Name) == "Shuttle.Hopper");
        var offset = peReader.PEHeaders.MetadataStartOffset
                     + reader.GetTableMetadataOffset(TableIndex.AssemblyRef)
                     + (MetadataTokens.GetRowNumber(handle) - 1) * reader.GetTableRowSize(TableIndex.AssemblyRef);

        BitConverter.GetBytes((ushort)major).CopyTo(bytes, offset);
        BitConverter.GetBytes((ushort)minor).CopyTo(bytes, offset + 2);

        File.WriteAllBytes(path, bytes);
    }

    private ServiceProvider Build(Dictionary<string, string?>? hostConfiguration = null)
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddHopper().UseTransportPlugins(new ConfigurationBuilder().AddInMemoryCollection(hostConfiguration ?? []).Build(), options =>
        {
            options.PluginFolder = PluginFolder;
            options.SettingsFolder = SettingsFolder;
        });

        return services.BuildServiceProvider();
    }

    private static object? GetOption(IServiceProvider serviceProvider, string configurationName, string propertyName)
    {
        var assembly = serviceProvider.GetRequiredService<ITransportFactoryService>().Get("rabbitmq").GetType().Assembly;
        var optionsType = assembly.GetType("Shuttle.Hopper.RabbitMQ.RabbitMQOptions")!;
        var monitorType = typeof(IOptionsMonitor<>).MakeGenericType(optionsType);
        var options = monitorType.GetMethod("Get")!.Invoke(serviceProvider.GetRequiredService(monitorType), [configurationName]);

        return optionsType.GetProperty(propertyName)!.GetValue(options);
    }

    private void AssertFails(string expectedMessage)
    {
        var exception = Assert.Throws<TransportPluginException>(() => Build())!;

        Assert.That(exception.Message, Does.Contain(expectedMessage));
    }

    [Test]
    public async Task Should_be_able_to_create_a_transport_from_an_isolated_plugin_async()
    {
        AddRabbitMQ();
        AddSettings();

        await using var serviceProvider = Build();

        var factory = serviceProvider.GetRequiredService<ITransportFactoryService>().Get("rabbitmq");
        var loadContext = AssemblyLoadContext.GetLoadContext(factory.GetType().Assembly)!;
        var transport = await factory.CreateAsync(new("rabbitmq://local/test-queue"));

        Assert.That(transport.Uri.TransportName, Is.EqualTo("test-queue"));
        Assert.That(loadContext, Is.Not.SameAs(AssemblyLoadContext.Default));
        Assert.That(loadContext.LoadFromAssemblyName(new("RabbitMQ.Client")).Location, Does.StartWith(PluginFolder));
        Assert.That(AssemblyLoadContext.Default.Assemblies.Select(item => item.GetName().Name), Does.Not.Contain("RabbitMQ.Client").And.Not.Contain(RabbitMQAssembly));

        var registration = serviceProvider.GetRequiredService<TransportPluginRegistration>();

        Assert.That(registration.Name, Is.EqualTo("rabbitmq"));
        Assert.That(registration.Scheme, Is.EqualTo("rabbitmq"));
        Assert.That(registration.ConfigurationNames, Is.EqualTo(new[] { "local" }));
    }

    [Test]
    public void Should_use_the_assembly_in_the_settings_file_name_by_default()
    {
        AddRabbitMQ("RabbitMQ");
        AddSettings("RabbitMQ", assembly: null);

        using var serviceProvider = Build();

        var registration = serviceProvider.GetRequiredService<TransportPluginRegistration>();

        Assert.That(registration.Name, Is.EqualTo("RabbitMQ"));
        Assert.That(Path.GetFileName(registration.AssemblyPath), Is.EqualTo($"{RabbitMQAssembly}.dll"));
    }

    [Test]
    public void Should_ignore_other_files_in_the_settings_folder()
    {
        AddRabbitMQ();
        AddSettings();

        foreach (var name in new[] { "appsettings.json", "logging.settings.json", "RabbitMQ.settings.json", "Shuttle.Hopper.Kafka.settings.inactive.json" })
        {
            File.WriteAllText(Path.Combine(SettingsFolder, name), "{}");
        }

        using var serviceProvider = Build();

        Assert.That(serviceProvider.GetServices<TransportPluginRegistration>().Single().Name, Is.EqualTo("rabbitmq"));
    }

    [Test]
    public void Should_override_settings_with_the_host_configuration()
    {
        AddRabbitMQ();
        AddSettings();

        using var serviceProvider = Build(new()
        {
            ["Shuttle:Hopper:Transports:rabbitmq:Options:local:Username"] = "host-user",
            ["Shuttle:Hopper:Transports:rabbitmq:Options:other:Host"] = "other-host"
        });

        Assert.That(GetOption(serviceProvider, "local", "Host"), Is.EqualTo("file-host"));
        Assert.That(GetOption(serviceProvider, "local", "Username"), Is.EqualTo("host-user"));
        Assert.That(GetOption(serviceProvider, "other", "Host"), Is.EqualTo("other-host"));
        Assert.That(serviceProvider.GetRequiredService<TransportPluginRegistration>().ConfigurationNames, Is.EquivalentTo(new[] { "local", "other" }));
    }

    [Test]
    public void Should_ignore_a_plugin_without_settings()
    {
        AddRabbitMQ();
        AddRabbitMQ("inactive");
        AddSettings();

        using var serviceProvider = Build();

        Assert.That(serviceProvider.GetServices<TransportPluginRegistration>().Single().Name, Is.EqualTo("rabbitmq"));
    }

    [Test]
    public async Task Should_accept_a_plugin_built_against_a_newer_minor_version_async()
    {
        AddRabbitMQ();
        AddSettings();
        SetReferencedHopperVersion(HopperVersion.Major, HopperVersion.Minor + 10);

        await using var serviceProvider = Build();

        var transport = await serviceProvider.GetRequiredService<ITransportFactoryService>().Get("rabbitmq").CreateAsync(new("rabbitmq://local/test-queue"));

        Assert.That(transport, Is.Not.Null);
    }

    [Test]
    public void Should_reject_a_plugin_built_against_another_major_version()
    {
        AddRabbitMQ();
        AddSettings();
        SetReferencedHopperVersion(HopperVersion.Major + 1, 0);

        AssertFails("different major version");
    }

    [Test]
    public void Should_reject_a_plugin_that_requires_a_newer_host()
    {
        AddGeneratedPlugin("generated", $"{HopperVersion.Major}.{HopperVersion.Minor + 1}.0");

        AssertFails("requires at least Shuttle.Hopper version");
    }

    [Test]
    public void Should_reject_a_type_that_is_not_a_plugin()
    {
        AddGeneratedPlugin("generated", HopperVersion.ToString(3));

        AssertFails("does not implement 'ITransportPlugin'");
    }

    [Test]
    public void Should_reject_an_assembly_without_the_plugin_attribute()
    {
        AddRabbitMQ();
        AddSettings(assembly: "RabbitMQ.Client");

        AssertFails("has no 'TransportPlugin' assembly attribute");
    }

    [Test]
    public void Should_fail_when_there_are_no_active_plugins()
    {
        AddRabbitMQ();

        AssertFails("No transport plugins have been configured");
    }

    [Test]
    public void Should_fail_when_the_assembly_does_not_exist()
    {
        AddSettings();

        AssertFails("could not be found");
    }

    [Test]
    public void Should_fail_when_the_assembly_is_not_a_name()
    {
        AddRabbitMQ();
        AddSettings(assembly: "../rabbitmq/Shuttle.Hopper.RabbitMQ");

        AssertFails("has an 'Assembly' value that is not an assembly name");
    }

    [Test]
    public void Should_fail_when_there_are_no_configuration_names()
    {
        AddRabbitMQ();
        AddSettings(options: new Dictionary<string, object>());

        AssertFails("requires an 'Options' section");
    }

    [Test]
    public void Should_fail_when_a_scheme_is_used_more_than_once()
    {
        AddRabbitMQ();
        AddRabbitMQ("rabbitmq-other");
        AddSettings();
        AddSettings("rabbitmq-other");

        AssertFails("has already been registered by transport plugin 'rabbitmq'");
    }
}
