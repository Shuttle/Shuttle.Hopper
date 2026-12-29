# Shuttle.Hopper.Plugins

Loads `Shuttle.Hopper` transports at runtime, which means that an application does not need to reference the transport packages that it may be configured to use.

## Installation

```bash
dotnet add package Shuttle.Hopper.Plugins
```

## Registration

```c#
services
    .AddHopper(options =>
    {
        configuration.GetSection(HopperOptions.SectionName).Bind(options);
    })
    .UseTransportPlugins(configuration, options =>
    {
        options.PluginFolder = "transports";
        options.SettingsFolder = "/etc/my-application";
    });
```

| Option | Default | Description |
| --- | --- | --- |
| `PluginFolder` | `"transports"` | The folder that contains a sub-folder for the binaries of each plugin. |
| `SettingsFolder` | | The folder that contains the settings file of each plugin, which may be the folder that contains `appsettings.json`. When empty, the application's base directory is used. |

Relative paths are relative to the application's base directory.

## Folders

```text
{PluginFolder}/RabbitMQ/Shuttle.Hopper.RabbitMQ.dll (and all its dependencies)
{SettingsFolder}/Shuttle.Hopper.RabbitMQ.settings.json
```

The settings file is named `Shuttle.Hopper.{plugin-name}.settings.json`, where the name of the plugin is that of its folder in the `PluginFolder`; these are case-sensitive on Linux. A plugin is only loaded when it has a settings file, so binaries may be deployed for transports that are not used.

A NuGet package does not contain its dependencies, so these have to be gathered into the plugin folder when the application is packaged or deployed. Nothing is downloaded when the application runs. The [`get-transport.ps1`](https://github.com/Shuttle/Shuttle.Hopper/blob/master/Shuttle.Hopper.Plugins/get-transport.ps1) script does this for one or more packages, and may be used in a CI/CD pipeline:

```powershell
./get-transport.ps1 -Package Shuttle.Hopper.RabbitMQ,Shuttle.Hopper.Kafka -Version {version} -OutputFolder ./transports
```

| Parameter | Default | Description |
| --- | --- | --- |
| `Package` | | One or more package names. The plugin folder has the name of the package without the `Shuttle.Hopper.` prefix. |
| `Version` | | The version of the packages. |
| `OutputFolder` | `transports` | The folder that contains the plugin folders. |
| `Runtime` | | Only includes the files for a runtime identifier, such as `linux-x64`, which reduces the size of transports with native libraries. |
| `Source` | | Additional NuGet sources. |
| `Framework` | `net10.0` | The target framework of the application. |

An existing plugin folder is replaced. The script requires PowerShell, the .NET SDK and access to the NuGet sources, whereas the application does not.

The folder can then be included in a container image that is based on that of the application:

```dockerfile
FROM my-application:1.0.0

COPY ./transports/ /app/transports/
```

Plugins run with the same permissions as the application, so the plugin folder should not be writable by untrusted users.

## Settings

For example, `Shuttle.Hopper.RabbitMQ.settings.json`:

```json
{
  "Options": {
    "local": {
      "Host": "127.0.0.1",
      "Username": "shuttle",
      "Password": "shuttle!"
    }
  }
}
```

Each child of `Options` is a configuration name, which is the host in the transport URI, e.g. `rabbitmq://local/queue-name`. The available options are those of the relevant transport.

The assembly that is loaded is `Shuttle.Hopper.{plugin-name}`. When the assembly of a transport has another name, that name is specified, without a path or extension, in an `Assembly` value next to `Options`.

Any value in `Options` may be overridden, or added, by the `Shuttle:Hopper:Transports:{plugin-name}` section of the `IConfiguration` instance passed to `UseTransportPlugins`. For example, when that configuration includes environment variables, a password may be provided as follows:

```text
Shuttle__Hopper__Transports__RabbitMQ__Options__local__Password
```

The transport URIs themselves (inbox, outbox and message routes) remain part of the `HopperOptions`.

## Loaded plugins

A `TransportPluginRegistration` singleton, containing the `Name`, `Scheme`, `ConfigurationNames` and `AssemblyPath`, is registered for each plugin that has been loaded.

A `TransportPluginException` is thrown by `UseTransportPlugins` when no plugin is active, or when a plugin cannot be loaded. Plugins are not reloaded; changes require a restart.

## Supported transports

| Transport | Assembly | Scheme |
| --- | --- | --- |
| Amazon SQS | `Shuttle.Hopper.AmazonSqs` | `amazonsqs` |
| Azure Event Hubs | `Shuttle.Hopper.AzureEventHubs` | `azureeh` |
| Azure Storage Queues | `Shuttle.Hopper.AzureStorageQueues` | `azuresq` |
| Kafka | `Shuttle.Hopper.Kafka` | `kafka` |
| RabbitMQ | `Shuttle.Hopper.RabbitMQ` | `rabbitmq` |
| Sql Server | `Shuttle.Hopper.SqlServer.Queue` | `sqlserver` |

Options that can only be set in code are not available to a plugin, with the following exceptions:

- Amazon SQS: `AccessKey`, `SecretKey` and, optionally, `SessionToken` may be specified in place of `AwsCredentials`. The default credential provider chain of the AWS SDK is used when there are no keys.
- Azure Event Hubs: `DefaultStartingPosition` may be `Earliest` or `Latest`.

The outbox support of the Sql Server transport (`UseOutboxDbContext<TDbContext>`) requires the `DbContext` type of the application, so the transport has to be referenced by the application in order to use it.

## Creating a plugin

Implement `ITransportPlugin` (in `Shuttle.Hopper`) and identify the implementation using the `TransportPlugin` assembly attribute:

```c#
[assembly: TransportPlugin(typeof(MyTransportPlugin))]

public class MyTransportPlugin : ITransportPlugin
{
    public string Scheme => "my-transport";

    public void Configure(HopperBuilder hopperBuilder, IConfiguration options)
    {
        hopperBuilder.UseMyTransport(builder =>
        {
            foreach (var section in options.GetChildren())
            {
                builder.Configure(section.Key, transportOptions => section.Bind(transportOptions));
            }
        });
    }
}
```

## Versions and isolation

Each plugin is loaded into its own `AssemblyLoadContext`, so its dependencies do not conflict with those of the application or other plugins. The exceptions are:

- `Shuttle.*` and `Microsoft.Extensions.*` assemblies are those of the application, when it has them, as these types are shared. Loading fails when the application's major version is older than that required by the plugin.
- `System.*` assemblies are those of the application when they are at least the version required by the plugin.

A plugin has to be built against the same major version of `Shuttle.Hopper` as that used by the application. The minor version may be newer, so an application does not need to be updated in order to use a newer transport. A transport that does rely on functionality added in a specific version should declare it, so that an older application rejects it:

```c#
[assembly: TransportPlugin(typeof(MyTransportPlugin), MinimumHopperVersion = "24.1.0")]
```

Applications that are trimmed, or published using native AOT, are not supported.

## Sample

The [PlugIns sample](https://github.com/Shuttle/Shuttle.Hopper.Samples/tree/master/PlugIns) sends and receives messages using the RabbitMQ transport loaded as a plugin.
