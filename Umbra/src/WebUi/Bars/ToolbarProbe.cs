using System.Diagnostics;

namespace Umbra.WebUi.Bars;

/// <summary>
/// Development: times the toolbar's per-frame draw and the widgets' 33 ms update for a few seconds, to compare
/// the classic and WebUI toolbars (<c>/umbra-webui toolbar probe [seconds]</c>). Costs nothing while idle.
/// </summary>
internal static class ToolbarProbe
{
    private static bool           _active;
    private static long           _until;
    private static long           _drawTicks, _updateTicks, _drawMax, _updateMax;
    private static int            _frames, _updates;
    private static Action<string>? _report;

    // Snapshot rebuilds (every 100 ms), pushes (rebuilds whose JSON changed), what they cost, and what changed.
    private static long                    _buildTicks, _serializeTicks, _pushTicks, _pushBytes;
    private static int                     _builds, _pushes;
    private static readonly Dictionary<string, int> _changed = [];

    public static bool Active => _active;

    public static void Rebuild(long buildTicks, long serializeTicks) { _builds++; _buildTicks += buildTicks; _serializeTicks += serializeTicks; }

    public static void Push(long ticks, int bytes, string? what)
    {
        _pushes++;
        _pushTicks += ticks;
        _pushBytes += bytes;
        if (what is not null) _changed[what] = _changed.GetValueOrDefault(what) + 1;
    }

    public static void Run(double seconds, Action<string> report)
    {
        _drawTicks = _updateTicks = _drawMax = _updateMax = 0;
        _frames    = _updates = 0;
        _buildTicks = _serializeTicks = _pushTicks = _pushBytes = 0;
        _builds     = _pushes = 0;
        _changed.Clear();
        _report    = report;
        _until     = Stopwatch.GetTimestamp() + (long)(seconds * Stopwatch.Frequency);
        _active    = true;
    }

    public static long Start() => _active ? Stopwatch.GetTimestamp() : 0;

    public static void EndDraw(long t0)
    {
        if (t0 == 0) return;
        long now = Stopwatch.GetTimestamp();
        long d   = now - t0;
        _drawTicks += d;
        _drawMax   =  Math.Max(_drawMax, d);
        _frames++;

        if (now < _until) return;

        _active = false;
        double ms(long t) => t * 1000.0 / Stopwatch.Frequency;
        _report?.Invoke(
            $"draw {ms(_drawTicks) / Math.Max(1, _frames):0.000} ms/frame (max {ms(_drawMax):0.00}, {_frames} frames), " +
            $"widget update {ms(_updateTicks) / Math.Max(1, _updates):0.000} ms/tick (max {ms(_updateMax):0.00}, {_updates} ticks); " +
            $"total {ms(_drawTicks + _updateTicks):0.0} ms" +
            (_builds == 0 ? "" :
                $"; snapshot: {_builds} builds {ms(_buildTicks) / _builds:0.000} ms + serialize {ms(_serializeTicks) / _builds:0.000} ms, " +
                $"{_pushes} pushes {ms(_pushTicks) / Math.Max(1, _pushes):0.000} ms, {_pushBytes / Math.Max(1, _pushes) / 1024.0:0.0} KB each; changed: " +
                string.Join(", ", _changed.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}×{kv.Value}")))
        );
    }

    public static void EndUpdate(long t0)
    {
        if (t0 == 0) return;
        long d = Stopwatch.GetTimestamp() - t0;
        _updateTicks += d;
        _updateMax   =  Math.Max(_updateMax, d);
        _updates++;
    }
}
