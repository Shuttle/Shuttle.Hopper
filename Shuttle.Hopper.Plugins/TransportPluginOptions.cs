namespace Shuttle.Hopper.Plugins;

public class TransportPluginOptions
{
    public const string DefaultFolder = "transports";

    /// <summary>
    ///     The host configuration section that contains the overrides, with a child section for each plugin name.
    /// </summary>
    public const string SectionName = "Shuttle:Hopper:Transports";

    /// <summary>
    ///     The folder that contains a sub-folder with the published output of each plugin. A relative path is relative to
    ///     the application's base directory.
    /// </summary>
    public string PluginFolder { get; set; } = DefaultFolder;

    /// <summary>
    ///     The folder that contains the `Shuttle.Hopper.{plugin-name}.settings.json` file of each active plugin. The
    ///     application's base directory is used when this is empty. A relative path is relative to the application's base
    ///     directory.
    /// </summary>
    public string SettingsFolder { get; set; } = string.Empty;
}
