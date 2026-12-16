using System.Net.Http;
using System.Windows;

namespace Brim.Plugins;

/// <summary>The version of the plugin interfaces. A plugin built for a higher major version is not loaded.</summary>
public static class PluginApi
{
    public const int Version = 1;
}

/// <summary>
/// A plugin: a button at the bottom of Brim's bar (below a separator) that opens a panel next to it,
/// like the built-in tools. Put the compiled dll in a "Plugins" folder next to Brim.exe or in
/// %LOCALAPPDATA%\Brim\Plugins (either loose, or in a subfolder with the same name as the dll, together
/// with the libraries it needs). Brim asks the user before turning on a plugin it has not seen before.
/// </summary>
/// <remarks>
/// The class needs a public constructor without parameters. Everything runs on the UI thread of Brim:
/// do the slow work (network, files) asynchronously. An exception that escapes from the plugin is
/// shown in its panel and in Settings → Plugins, it does not stop Brim.
/// The panel can use Brim's styles by key, e.g. Style="{StaticResource PanelTitle}" (see the guide).
/// </remarks>
public interface IBrimPlugin
{
    /// <summary>Unique and never changing, e.g. "mariorossi.stocks": the settings are saved under it.</summary>
    string Id { get; }

    /// <summary>Shown in the tooltip of the button and in Settings → Plugins.</summary>
    string Name { get; }

    /// <summary>The icon: a character of the "Segoe Fluent Icons" font, e.g. "".</summary>
    string Glyph { get; }

    /// <summary>Who made it (shown in Settings → Plugins).</summary>
    string Author => "";

    /// <summary>Width of the panel, in device-independent pixels.</summary>
    double PanelWidth => 340;

    /// <summary>Called once, when Brim starts (before any panel). Keep it quick.</summary>
    void Start(IPluginHost host);

    /// <summary>The content of the panel: created again every time it opens.</summary>
    FrameworkElement CreatePanel();

    /// <summary>A short text on the button (e.g. "3" or "+1.2%"); null = none.</summary>
    string? IconBadge => null;

    /// <summary>Raise it when <see cref="IconBadge"/> changes.</summary>
    event Action? IconBadgeChanged;

    /// <summary>Called when Brim closes.</summary>
    void Stop() { }
}

/// <summary>What Brim offers to a plugin.</summary>
public interface IPluginHost
{
    /// <summary>A folder of its own for settings and data: %LOCALAPPDATA%\Brim\Plugins\Data\&lt;Id&gt; (already created).</summary>
    string DataFolder { get; }

    /// <summary>A shared HttpClient (with a "Brim/x.y" user agent). Do not dispose it.</summary>
    HttpClient Http { get; }

    /// <summary>The version of Brim that is running.</summary>
    Version BrimVersion { get; }

    /// <summary>Opens a web address in the browser.</summary>
    void OpenUrl(string url);

    /// <summary>Writes a line in %LOCALAPPDATA%\Brim\Plugins\plugins.log (with the time and the plugin id).</summary>
    void Log(string message);
}
