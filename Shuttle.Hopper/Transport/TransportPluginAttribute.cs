using Shuttle.Contract;

namespace Shuttle.Hopper;

/// <summary>
///     Identifies the <see cref="ITransportPlugin" /> implementation in a transport assembly.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class TransportPluginAttribute(Type type) : Attribute
{
    /// <summary>
    ///     The lowest version of `Shuttle.Hopper` that the plugin can run on, e.g. "23.3.0". When not set, any version with
    ///     the same major version is accepted.
    /// </summary>
    public string? MinimumHopperVersion { get; set; }

    public Type Type { get; } = Guard.AgainstNull(type);
}
