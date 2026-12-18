using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Umbra.WebUi.Internal;

/// <summary>
/// A host whose windows discard everything except the serialization. Running the real open path against it
/// on a background thread compiles and initializes that path before the user first opens a window.
/// </summary>
internal sealed class WarmUpHost : IWebUiHost
{
    public IUmbraWebWindow CreateWindow(WebUiWindowSpec spec) => new Window(spec.Key);

    public void Dispose() { }

    private sealed class Window(string key) : IUmbraWebWindow
    {
        public string Key    => key;
        public bool   IsOpen => false;
        public bool   IsVisible => false;
        public bool   IsFocused => false;
        public Vector2? Position { get; set; }
        public Vector2? Size     { get; set; }

        public event Action? Closed { add { } remove { } }

        public void Show() { }
        public void Hide() { }
        public void Standby() { }

        public void SetState<T>(string channel, T value, JsonTypeInfo<T> type) => JsonSerializer.SerializeToElement(value, type);

        public void OnCommand(string name, Func<JsonElement, object?> handler) { }

        public void Emit(string eventName, object? payload = null) { }

        public void Dispose() { }
    }
}
