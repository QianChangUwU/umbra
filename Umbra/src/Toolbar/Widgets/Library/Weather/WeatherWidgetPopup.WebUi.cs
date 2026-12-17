using Umbra.WebUi.Popups;

namespace Umbra.Widgets;

/// <summary>WebUI version: the forecast as data (views/WeatherView.tsx), read from the current zone.</summary>
internal partial class WeatherWidgetPopup
{
    internal override bool HasWebUi => true;

    internal override PopupBody? BuildWebUiBody(Dictionary<string, Action> clicks)
    {
        if (!_zoneManager.HasCurrentZone) return null;

        var zone    = _zoneManager.CurrentZone;
        var current = zone.CurrentWeather;
        if (current is null) return null;

        List<WeatherItem> items = [];
        for (var i = 1; i <= Math.Min(MaxEntries, 8u); i++) {
            WeatherForecast? item = zone.WeatherForecast.ElementAtOrDefault(i);
            if (item is null) break;
            items.Add(new(item.IconId, item.Name, I18N.FormatTime(item.TimeSpan, TimeFormat)));
        }

        return new(Weather: new(current.IconId, current.Name, zone.Name, Umbra.WebUi.Internal.ThemeTokens.ToCss(0xFF000000 | GetDominantColor(current.IconId)), items));
    }
}
