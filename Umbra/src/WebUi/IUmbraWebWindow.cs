using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Umbra.WebUi;

/// <summary>
/// A window rendered by the WebUI frontend. The rest of Umbra only talks to WebUI through this
/// interface, so no Umbra type outside <c>WebUi/Internal</c> references Soil's WebView API
/// (which does not exist on other Dalamud builds).
/// </summary>
internal interface IUmbraWebWindow : IDisposable
{
    string Key    { get; }
    bool   IsOpen { get; }

    /// <summary>Open and actually drawn (false during cutscenes, GPose or with the UI hidden). Push data only then.</summary>
    bool   IsVisible { get; }

    /// <summary>Whether the window has ImGui focus (popups close when they lose it).</summary>
    bool IsFocused { get; }

    /// <summary>Screen position of the window; set by popups every frame. Null lets ImGui decide.</summary>
    Vector2? Position { get; set; }

    /// <summary>Window size; set by popups from the measured content. Null keeps the current size.</summary>
    Vector2? Size { get; set; }

    event Action? Closed;

    void Show();
    /// <summary>Closes the window. Dalamud reclaims a page closed for 30 s; opening it again reloads the page.</summary>
    void Hide();
    /// <summary>
    /// Keeps the window open but not drawn (Dalamud's warm standby): the page keeps running and is never reclaimed,
    /// so it can still answer while hidden. For windows that wait for the page before showing (popups).
    /// </summary>
    void Standby();

    /// <summary>Publishes the full value of a state channel; the page keeps the last value per channel.</summary>
    void SetState<T>(string channel, T value, JsonTypeInfo<T> type);

    /// <summary>Registers a command the page can invoke. The handler runs on the framework thread.</summary>
    void OnCommand(string name, Func<JsonElement, object?> handler);

    /// <summary>Sends a one-off event to the page (development hooks such as <c>dev.scroll</c>).</summary>
    void Emit(string eventName, object? payload = null);
}

/// <param name="Popup">A toolbar popup: not resizable, no remembered layout, no fade, always on top.</param>
/// <param name="Overlay">The live toolbar: like a popup, but not kept on top.</param>
internal sealed record WebUiWindowSpec(string Key, string Title, string Route, Vector2 Size, Vector2 MinSize, Vector2 MaxSize, bool Popup = false, bool Overlay = false);

internal interface IWebUiHost : IDisposable
{
    IUmbraWebWindow CreateWindow(WebUiWindowSpec spec);

    /// <summary>
    /// The bytes a page would get for a resource path ("icon/60001", "uld/…"), for pages viewed outside the game
    /// (the WebUI overview export). Null if the path has no handler or nothing to show.
    /// </summary>
    Task<byte[]?> GetResourceAsync(string path) => Task.FromResult<byte[]?>(null);
}
