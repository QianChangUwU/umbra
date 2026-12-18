using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Umbra.WebUi.Theming;

/// <summary>
/// A window that is never shown: it keeps what the bindings publish (channel → JSON), so the overview export can
/// reuse the real form and toolbar builders. Commands are ignored.
/// </summary>
internal sealed class RecordingWindow(string key) : IUmbraWebWindow
{
    public Dictionary<string, JsonElement> States { get; } = [];

    public string   Key       => key;
    public bool     IsOpen    => true;
    public bool     IsVisible => true;
    public bool     IsFocused => false;
    public Vector2? Position  { get; set; }
    public Vector2? Size      { get; set; }

#pragma warning disable CS0067 // Never raised: the window is never shown.
    public event Action? Closed;
#pragma warning restore CS0067

    public void Show() { }
    public void Hide() { }
    public void Standby() { }

    public void SetState<T>(string channel, T value, JsonTypeInfo<T> type) =>
        States[channel] = JsonSerializer.SerializeToElement(value, type);

    public void OnCommand(string name, Func<JsonElement, object?> handler) { }
    public void Emit(string eventName, object? payload = null) { }
    public void Dispose() { }
}
