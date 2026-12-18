using System.Text.Json;
using Umbra.WebUi.Forms;
using Umbra.Widgets;
using Umbra.Widgets.System;

namespace Umbra.WebUi.Widgets;

/// <param name="FormId">The form on <c>form.&lt;id&gt;</c> holding the widget's settings.</param>
/// <param name="CanPaste">Whether the clipboard holds settings copied from a widget of the same kind.</param>
internal sealed record WidgetEditorState(string Title, string FormId, bool CanPaste);

/// <summary>
/// WebUI version of the widget instance editor (classic: <c>VariablesEditorWindow</c> opened by
/// <see cref="WidgetInstanceEditor"/>). One window is reused for whichever widget is being edited.
/// </summary>
internal sealed class WebUiWidgetEditor(IWebUiHost host) : IDisposable
{
    private IUmbraWebWindow? _window;
    private ToolbarWidget?   _widget;
    private FormBinding?     _form;

    public void Open(ToolbarWidget widget)
    {
        _window ??= CreateWindow();

        if (_widget != widget) {
            _form?.Dispose();
            _widget = widget;
            _form   = new FormBinding(_window, new WidgetFormSource(widget));
        }

        PublishState();
        _form!.Flush();
        _window.Show();
    }

    /// <summary>Development: forwards an event to the page (see <c>/umbra-webui picker|scroll</c>).</summary>
    public void EmitDev(string name, object? payload) => _window?.Emit(name, payload);

    public void CloseIfShowing(ToolbarWidget widget)
    {
        if (_widget != widget) return;
        _window?.Hide();
        Release();
    }

    private IUmbraWebWindow CreateWindow()
    {
        var window = host.CreateWindow(new WebUiWindowSpec(
            "widget-editor",
            "Umbra Widget",
            "widget",
            new(640, 600),
            new(480, 360),
            new(1200, 1000)
        ));

        window.Closed += Release;

        window.OnCommand(WebUiContracts.CommandFormSet, p => Form(p)?.Set(p.GetProperty("field").GetString()!, p.GetProperty("value")) ?? false);
        window.OnCommand(WebUiContracts.CommandFormReset, p => Form(p)?.Reset(p.GetProperty("field").GetString()!) ?? false);
        window.OnCommand(WebUiContracts.CommandFormAction, p => Form(p)?.Invoke(
            p.GetProperty("field").GetString()!,
            p.GetProperty("action").GetString()!,
            p.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null
        ) ?? false);
        window.OnCommand(WebUiContracts.CommandFormRefresh, p => {
            Form(p)?.Flush();
            return null;
        });

        window.OnCommand(WebUiContracts.CommandWidgetCopy, _ => {
            _widget?.CopyInstanceSettingsToClipboard();
            PublishState();
            return null;
        });

        window.OnCommand(WebUiContracts.CommandWidgetPaste, _ => {
            _widget?.PasteInstanceSettingsFromClipboard();
            return null;
        });

        window.OnCommand(WebUiContracts.CommandWidgetRefresh, _ => {
            PublishState();
            return null;
        });

        window.OnCommand(WebUiContracts.CommandWidgetOpenClassic, _ => {
            if (_widget is { } widget) {
                _window?.Hide();
                Framework.Service<WidgetInstanceEditor>().OpenClassicEditor(widget);
            }
            return null;
        });

        return window;
    }

    private FormBinding? Form(JsonElement payload)
    {
        string? id = payload.TryGetProperty("form", out var f) ? f.GetString() : null;
        return _form is not null && _form.FormId == id ? _form : null;
    }

    private void PublishState()
    {
        if (_window is null || _widget is null || _form is null) return;

        _window.SetState(
            WebUiContracts.ChannelWidgetEditor,
            new WidgetEditorState(_widget.GetInstanceName(), _form.FormId, Framework.Service<WidgetManager>().HasInstanceClipboardData(_widget)),
            WebUiJson.Default.WidgetEditorState
        );
    }

    /// <summary>Stops listening to the widget once the window is closed, so a hidden window keeps nothing alive.</summary>
    private void Release()
    {
        _form?.Dispose();
        _form   = null;
        _widget = null;
    }

    /// <summary>
    /// Runs the form and state serialization once off the framework thread (see <c>WebUiService.WarmUpInBackground</c>).
    /// Only reads the widgets' configuration; clipboard and windows are not touched.
    /// </summary>
    public static void WarmUp(IEnumerable<ToolbarWidget> widgets)
    {
        foreach (ToolbarWidget widget in widgets.DistinctBy(w => w.GetType())) {
            using var source = new WidgetFormSource(widget);
            JsonSerializer.SerializeToElement(source.Build(), WebUiJson.Default.FormState);
        }

        JsonSerializer.SerializeToElement(new WidgetEditorState("", "", false), WebUiJson.Default.WidgetEditorState);
    }

    public void Dispose()
    {
        Release();
        _window?.Dispose();
        _window = null;
    }
}
