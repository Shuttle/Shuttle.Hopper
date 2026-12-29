namespace Shuttle.Hopper.Plugins;

/// <summary>
///     Describes a transport plugin that has been loaded. An instance is registered as a singleton for each plugin.
/// </summary>
/// <param name="Name">The name of the plugin's folder.</param>
/// <param name="Scheme">The URI scheme of the transport.</param>
/// <param name="ConfigurationNames">The configuration names, which are used as the host of a transport URI.</param>
/// <param name="AssemblyPath">The path of the assembly that contains the plugin.</param>
public record TransportPluginRegistration(string Name, string Scheme, IReadOnlyCollection<string> ConfigurationNames, string AssemblyPath);
