using QueryCat.Backend.Core.Plugins;

namespace QueryCat.Backend.ThriftPlugins;

/// <summary>
/// The exception occurs when plugin proxy is not found in its default location.
/// </summary>
public sealed class ProxyNotFoundException : PluginException
{
    /// <summary>
    /// Plugin name that was not found.
    /// </summary>
    public string PluginName { get; }

    public ProxyNotFoundException(string pluginName)
        : base(string.Format(Resources.Errors.CannotFindPluginsProxy, pluginName))
    {
        PluginName = pluginName;
    }
}
