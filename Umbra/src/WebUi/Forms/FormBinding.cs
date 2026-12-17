using System.Text.Json;

namespace Umbra.WebUi.Forms;

/// <summary>
/// Publishes one <see cref="IFormSource"/> to a window on channel <c>form.&lt;id&gt;</c>. Changes are coalesced
/// and pushed at most once per frame, and only while the window is open.
/// </summary>
internal sealed class FormBinding : IDisposable
{
    private readonly IUmbraWebWindow _window;
    private readonly IFormSource     _source;
    private readonly string          _channel;

    private bool _dirty = true;
    private bool _sent;

    /// <summary>
    /// Publishes if anything changed since the last push (or nothing was pushed yet). Opening the window calls this
    /// instead of <see cref="Flush"/>: the sources report their changes, and the channel keeps the last value
    /// for the page, so rebuilding every form on every open only costs time (O-38).
    /// </summary>
    public void FlushIfChanged()
    {
        if (_dirty || !_sent) Flush();
    }

    public string FormId => _source.Id;

    public FormBinding(IUmbraWebWindow window, IFormSource source)
    {
        _window  = window;
        _source  = source;
        _channel = WebUiContracts.FormChannel(source.Id);

        _source.Changed += MarkDirty;
        Framework.DalamudFramework.Update += OnUpdate;
    }

    public void Dispose()
    {
        Framework.DalamudFramework.Update -= OnUpdate;
        _source.Changed -= MarkDirty;
        _source.Dispose();
    }

    public bool Set(string fieldId, JsonElement value)
    {
        bool ok = _source.Set(fieldId, value);
        _dirty = true; // Re-publish even when rejected, so the page drops its optimistic value.
        return ok;
    }

    public bool Reset(string fieldId)
    {
        bool ok = _source.Reset(fieldId);
        _dirty = true;
        return ok;
    }

    public bool Invoke(string fieldId, string actionId, string? text)
    {
        bool ok = _source.Invoke(fieldId, actionId, text);
        _dirty = true;
        return ok;
    }

    /// <summary>Publishes now, e.g. right before the window is shown.</summary>
    public void Flush()
    {
        _dirty = false;
        _sent  = true;
        _window.SetState(_channel, _source.Build(), WebUiJson.Default.FormState);
    }

    private void MarkDirty() => _dirty = true;

    private void OnUpdate(IFramework _)
    {
        // Not while hidden (cutscene, GPose, UI off): the change stays dirty and goes out when it shows again.
        if (_dirty && _window.IsVisible) Flush();
    }
}
