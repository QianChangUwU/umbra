using System.Runtime.CompilerServices;

namespace Umbra.WebUi.Internal;

/// <summary>
/// The only place that triggers loading of Soil's WebView types. Kept out of line so that the JIT
/// never touches <see cref="WebUiHost"/> on a Dalamud build without WebView.
/// </summary>
internal static class WebUiBootstrap
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static IWebUiHost? TryCreateHost()
    {
        try {
            return Framework.DalamudPlugin.Create<WebUiHost>();
        } catch (Exception e) {
            Logger.Error($"[WebUi] Failed to create the WebUI host: {e}");
            return null;
        }
    }
}
