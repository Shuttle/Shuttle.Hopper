using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shuttle.Contract;

namespace Shuttle.Hopper.Plugins;

public static class HopperBuilderExtensions
{
    private const string AssemblyPrefix = "Shuttle.Hopper.";
    private const string SettingsSuffix = ".settings.json";

    extension(HopperBuilder hopperBuilder)
    {
        /// <summary>
        ///     Loads, and registers, each transport plugin that has a `Shuttle.Hopper.{plugin-name}.settings.json` file. Values in the
        ///     `Shuttle:Hopper:Transports:{plugin-name}` section of the given configuration override those in the file.
        /// </summary>
        public HopperBuilder UseTransportPlugins(IConfiguration configuration, Action<TransportPluginOptions>? configureOptions = null)
        {
            Guard.AgainstNull(hopperBuilder);
            Guard.AgainstNull(configuration);

            var options = new TransportPluginOptions();

            configureOptions?.Invoke(options);

            var pluginFolder = GetFullPath(Guard.AgainstEmpty(options.PluginFolder));
            var settingsFolder = string.IsNullOrWhiteSpace(options.SettingsFolder) ? AppContext.BaseDirectory : GetFullPath(options.SettingsFolder);

            var settingsPaths = Directory.Exists(settingsFolder)
                ? Directory.GetFiles(settingsFolder, $"{AssemblyPrefix}*{SettingsSuffix}")
                    .OrderBy(GetPluginName, StringComparer.Ordinal)
                    .ToList()
                : [];

            if (settingsPaths.Count == 0)
            {
                throw new TransportPluginException(string.Format(Resources.NoTransportPluginsException, settingsFolder));
            }

            foreach (var settingsPath in settingsPaths)
            {
                hopperBuilder.AddTransportPlugin(configuration, pluginFolder, settingsPath);
            }

            return hopperBuilder;
        }

        private void AddTransportPlugin(IConfiguration configuration, string pluginFolder, string settingsPath)
        {
            var name = GetPluginName(settingsPath);
            var settings = new ConfigurationBuilder().AddJsonFile(settingsPath).Build();
            var assemblyName = settings["Assembly"];

            if (string.IsNullOrWhiteSpace(assemblyName))
            {
                assemblyName = $"{AssemblyPrefix}{name}";
            }

            if (assemblyName.IndexOfAny(['/', '\\', ':']) >= 0)
            {
                throw new TransportPluginException(string.Format(Resources.AssemblyNameException, settingsPath));
            }

            var transportOptions = new ConfigurationBuilder()
                .AddConfiguration(settings)
                .AddConfiguration(configuration.GetSection($"{TransportPluginOptions.SectionName}:{name}"))
                .Build()
                .GetSection("Options");

            var configurationNames = transportOptions.GetChildren().Select(section => section.Key).ToList();

            if (configurationNames.Count == 0)
            {
                throw new TransportPluginException(string.Format(Resources.OptionsMissingException, settingsPath));
            }

            var assemblyPath = Path.Combine(pluginFolder, name, $"{assemblyName}.dll");

            if (!File.Exists(assemblyPath))
            {
                throw new TransportPluginException(string.Format(Resources.AssemblyNotFoundException, name, assemblyPath));
            }

            var plugin = CreatePlugin(name, assemblyPath);

            var registration = hopperBuilder.Services
                .Where(descriptor => !descriptor.IsKeyedService)
                .Select(descriptor => descriptor.ImplementationInstance)
                .OfType<TransportPluginRegistration>()
                .FirstOrDefault(item => item.Scheme.Equals(plugin.Scheme, StringComparison.OrdinalIgnoreCase));

            if (registration != null)
            {
                throw new TransportPluginException(string.Format(Resources.DuplicateSchemeException, name, plugin.Scheme, registration.Name));
            }

            try
            {
                plugin.Configure(hopperBuilder, transportOptions);
            }
            catch (Exception ex) when (ex is not TransportPluginException)
            {
                throw new TransportPluginException(string.Format(Resources.LoadException, name, assemblyPath, ex.Message), ex);
            }

            hopperBuilder.Services.AddSingleton(new TransportPluginRegistration(name, plugin.Scheme, configurationNames.AsReadOnly(), assemblyPath));
        }
    }

    private static string GetPluginName(string settingsPath)
    {
        return Path.GetFileName(settingsPath)[AssemblyPrefix.Length..^SettingsSuffix.Length];
    }

    private static ITransportPlugin CreatePlugin(string name, string assemblyPath)
    {
        try
        {
            var assembly = new TransportPluginLoadContext(name, assemblyPath).LoadFromAssemblyPath(assemblyPath);
            var hopperVersion = typeof(ITransportPlugin).Assembly.GetName().Version!;
            var referencedVersion = assembly.GetReferencedAssemblies().FirstOrDefault(item => item.Name == typeof(ITransportPlugin).Assembly.GetName().Name)?.Version;

            if (referencedVersion != null && referencedVersion.Major != hopperVersion.Major)
            {
                throw new TransportPluginException(string.Format(Resources.HopperMajorVersionException, name, referencedVersion, hopperVersion));
            }

            var attribute = assembly.GetCustomAttribute<TransportPluginAttribute>()
                            ?? throw new TransportPluginException(string.Format(Resources.AttributeMissingException, name, assemblyPath));

            if (!string.IsNullOrWhiteSpace(attribute.MinimumHopperVersion) && Version.Parse(attribute.MinimumHopperVersion) > hopperVersion)
            {
                throw new TransportPluginException(string.Format(Resources.MinimumHopperVersionException, name, attribute.MinimumHopperVersion, hopperVersion));
            }

            return Activator.CreateInstance(attribute.Type) as ITransportPlugin
                   ?? throw new TransportPluginException(string.Format(Resources.PluginTypeException, name, attribute.Type.FullName));
        }
        catch (Exception ex) when (ex is not TransportPluginException)
        {
            throw new TransportPluginException(string.Format(Resources.LoadException, name, assemblyPath, ex.Message), ex);
        }
    }

    private static string GetFullPath(string path)
    {
        return Path.GetFullPath(path, AppContext.BaseDirectory);
    }
}
