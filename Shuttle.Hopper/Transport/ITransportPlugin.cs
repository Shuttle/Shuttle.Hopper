using Microsoft.Extensions.Configuration;

namespace Shuttle.Hopper;

/// <summary>
///     The entry point of a transport that is loaded at runtime. The implementation is identified by the
///     <see cref="TransportPluginAttribute" /> of its assembly and requires a public parameterless constructor.
/// </summary>
public interface ITransportPlugin
{
    /// <summary>
    ///     The URI scheme of the transport; should be the same as that of its <see cref="ITransportFactory" />.
    /// </summary>
    string Scheme { get; }

    /// <summary>
    ///     Registers the transport.
    /// </summary>
    /// <param name="hopperBuilder">The builder to register the transport with.</param>
    /// <param name="options">The transport options, with a child section for each configuration name.</param>
    void Configure(HopperBuilder hopperBuilder, IConfiguration options);
}
