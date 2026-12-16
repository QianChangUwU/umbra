using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Dalamud.Interface.WebView;

namespace Umbra.WebUi.Internal;

internal sealed class WebUiWindow : IUmbraWebWindow
{
    public string Key    { get; }
    public bool   IsOpen => _web.IsOpen;
    public bool   IsVisible => _web.IsVisible;

    public event Action? Closed;
    public event Action? Disposed;

    private readonly IWebWindow _web;
    private bool                _disposed;

    public WebUiWindow(string key, IWebWindow web)
    {
        Key  = key;
        _web = web;

        _web.Closed += OnClosed;
        // Development driver results (/umbra-webui do ...), see UI/src/lib/devDriver.ts.
        OnCommand("dev.report", p => {
            string message = $"[Umbra WebUI {key}] {p.GetProperty("message").GetString()}";
            if (p.GetProperty("ok").GetBoolean()) Framework.Service<IChatGui>().Print(message);
            else Framework.Service<IChatGui>().PrintError(message);
            return null;
        });
        OnCommand(WebUiContracts.CommandWindowClose, _ => {
            Hide();
            return null;
        });
    }

    public void Show()
    {
        _web.IsOpen = true;
        _web.BringToFront();
    }

    public void Hide() => _web.IsOpen = false;

    public void SetState<T>(string channel, T value, JsonTypeInfo<T> type) =>
        _web.Bridge.SetState(channel, JsonSerializer.SerializeToElement(value, type));

    public void OnCommand(string name, Func<JsonElement, object?> handler)
    {
        // Bridge commands arrive on the thread pool; Umbra's config and windows live on the framework thread.
        _web.Bridge.RegisterCommand(name, payload => Framework.DalamudFramework.RunOnFrameworkThread(() => handler(payload)));
    }

    public void Emit(string eventName, object? payload = null) => _web.Bridge.Emit(eventName, payload);

    private void OnClosed() => Closed?.Invoke();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed    =  true;
        _web.Closed -= OnClosed;
        _web.Dispose();
        Disposed?.Invoke();
    }
}
