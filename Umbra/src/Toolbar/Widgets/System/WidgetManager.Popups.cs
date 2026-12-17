namespace Umbra.Widgets.System;

internal partial class WidgetManager
{
    internal event Action<WidgetPopup>? OnPopupOpened;
    internal event Action<WidgetPopup>? OnPopupClosed;

    private WidgetPopup?   _currentPopup;
    private ToolbarWidget? _currentActivator;

    /// <summary>
    /// True if a popup is currently open.
    /// </summary>
    public bool HasOpenPopup => _currentPopup != null;

    /// <summary>
    /// Opens the given popup attached to the specified activator.
    /// </summary>
    private void OpenPopup(ToolbarWidget activator, WidgetPopup popup)
    {
        if (_currentActivator == activator && _currentPopup == popup) {
            return;
        }

        ClosePopup();

        popup.Reset();

        _currentActivator = activator;
        _currentPopup     = popup;

        _currentPopup.OnPopupOpen += InvokeOnPopupOpened;

        Toolbar.AllowAutoHide = false;
    }

    /// <summary>
    /// Opens the popup attached to the specified activator, but only if a
    /// popup is currently open.
    /// </summary>
    private void OpenPopupIfAnyIsOpen(ToolbarWidget activator, WidgetPopup popup)
    {
        if (_currentActivator is null && _currentPopup is null) return;
        OpenPopup(activator, popup);
    }

    private void ClosePopup()
    {
        if (_currentPopup != null) {
            ClipRects.RemoveClipRect($"Umbra.Popup.{_currentActivator?.Id}");
            _currentPopup.OnPopupOpen -= InvokeOnPopupOpened;
            OnPopupClosed?.Invoke(_currentPopup);
        }

        _currentPopup?.Reset();

        _currentActivator = null;
        _currentPopup     = null;

        Toolbar.AllowAutoHide = true;
    }

    private int           _devFrames;
    private List<double>? _devTimes;
    private Action<string>? _devReport;

    /// <summary>Development: opens <paramref name="widget"/>'s popup and reports how long its first frames take.</summary>
    internal bool DevOpenPopup(ToolbarWidget widget, Action<string> report)
    {
        if (widget.Popup is null) return false;
        ClosePopup();
        OpenPopup(widget, widget.Popup);
        _devFrames = 10;
        _devTimes  = [];
        _devReport = report;
        return true;
    }

    internal void DevClosePopup() => ClosePopup();

    [OnDraw(executionOrder: 0)]
    private void OnUpdatePopups()
    {
        if (_currentPopup is null || _currentActivator is null) return;

        long t0 = _devFrames > 0 ? global::System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        bool rendered = _currentPopup.Render(_currentActivator);

        if (_devFrames > 0) {
            _devTimes!.Add(global::System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
            if (--_devFrames == 0) _devReport?.Invoke(string.Join(" ", _devTimes.Select(t => t.ToString("0.00"))));
        }

        if (!rendered) {
            ClosePopup();
            return;
        }

        ClipRects.SetClipRect($"Umbra.Popup.{_currentActivator.Id}", _currentPopup.Position, _currentPopup.Size);
    }

    private void InvokeOnPopupOpened()
    {
        if (null != _currentPopup) OnPopupOpened?.Invoke(_currentPopup);
    }
}
