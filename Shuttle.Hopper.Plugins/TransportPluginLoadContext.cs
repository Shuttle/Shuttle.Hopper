using System.Reflection;
using System.Runtime.Loader;

namespace Shuttle.Hopper.Plugins;

/// <summary>
///     Isolates the dependencies of a plugin from those of the host, except for the assemblies that have to be shared in
///     order for types to be exchanged between them.
/// </summary>
internal class TransportPluginLoadContext(string name, string assemblyPath) : AssemblyLoadContext(name)
{
    private readonly AssemblyDependencyResolver _resolver = new(GetComponentPath(assemblyPath));

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (string.IsNullOrEmpty(assemblyName.CultureName))
        {
            var hostAssembly = FindHostAssembly(assemblyName);

            if (hostAssembly != null)
            {
                return hostAssembly;
            }
        }

        var path = _resolver.ResolveAssemblyToPath(assemblyName);

        return path == null ? null : LoadFromAssemblyPath(path);
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);

        return path == null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
    }

    // The dependencies are described by a file that is named after the project that was published, which is not that of the
    // plugin assembly when the plugin folder was created by publishing a project that references the transport package.
    private static string GetComponentPath(string assemblyPath)
    {
        const string extension = ".deps.json";

        if (File.Exists(Path.ChangeExtension(assemblyPath, extension)))
        {
            return assemblyPath;
        }

        var componentPaths = Directory.GetFiles(Path.GetDirectoryName(assemblyPath)!, $"*{extension}")
            .Select(path => $"{path[..^extension.Length]}.dll")
            .Where(File.Exists)
            .ToList();

        return componentPaths.Count == 1 ? componentPaths[0] : assemblyPath;
    }

    private Assembly? FindHostAssembly(AssemblyName assemblyName)
    {
        var simpleName = assemblyName.Name ?? string.Empty;
        var isContract = simpleName.StartsWith("Shuttle.", StringComparison.OrdinalIgnoreCase) ||
                         simpleName.StartsWith("Microsoft.Extensions.", StringComparison.OrdinalIgnoreCase);

        if (!isContract && !simpleName.StartsWith("System.", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        Assembly hostAssembly;

        try
        {
            // The version is omitted since the runtime would otherwise reject a host assembly with a lower minor version.
            hostAssembly = Default.LoadFromAssemblyName(new AssemblyName(simpleName));
        }
        catch (FileNotFoundException)
        {
            return null;
        }

        var hostVersion = hostAssembly.GetName().Version;

        if (assemblyName.Version == null || hostVersion == null)
        {
            return hostAssembly;
        }

        if (!isContract)
        {
            // The plugin's own copy of a `System` assembly is used when that of the host is too old.
            return hostVersion >= assemblyName.Version ? hostAssembly : null;
        }

        // Falling back to the plugin's own copy of a contract would result in types that only appear to be the same.
        return hostVersion.Major >= assemblyName.Version.Major
            ? hostAssembly
            : throw new TransportPluginException(string.Format(Resources.SharedAssemblyVersionException, Name, assemblyName.Name, assemblyName.Version, hostVersion));
    }
}
