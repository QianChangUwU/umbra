using System.Text.Json;
using Umbra.WebUi.Popups;

namespace Umbra.Widgets;

/// <summary>
/// WebUI version: the popup window draws the mixer from this snapshot (views/VolumeView.tsx), read straight from
/// the game config every snapshot. No Una nodes are bound or updated; changes go through the same methods as the
/// classic sliders and buttons, so presets follow along.
/// </summary>
internal sealed partial class VolumeWidgetPopup
{
    internal override bool HasWebUi => true;

    /// <summary>Preset buttons as in popup_volume.xml: id and icon.</summary>
    private static readonly (string Id, uint Icon)[] PresetDefs = [
        ("preset-1", 66162), ("preset-2", 66163), ("preset-3", 66164), ("preset-4", 66165), ("preset-5", 66166),
    ];

    internal override PopupBody BuildWebUiBody(Dictionary<string, Action> clicks)
    {
        List<VolumePresetButton> presets = [];
        string? presetName = null;

        if (ShowPresets) {
            foreach (var (id, icon) in PresetDefs) {
                presets.Add(new(id, icon, id == _currentPresetId));
                clicks[$"preset:{id}"] = () => SetActivePreset(id);
            }

            if (_currentPresetId != string.Empty && _presets.TryGetValue(_currentPresetId, out var preset)) {
                presetName = preset.Name;
            }
        }

        List<VolumeChannel> channels = [];
        foreach (var def in ChannelDefs) {
            bool visible = def.Id switch {
                "BGM"  => ShowBgm,
                "SFX"  => ShowSfx,
                "VOC"  => ShowVoc,
                "AMB"  => ShowAmb,
                "SYS"  => ShowSys,
                "PERF" => ShowPerf,
                _      => true,
            };
            if (!visible) continue;

            bool muted = _gameConfig.System.GetBool(def.Mute);
            bool bg    = _gameConfig.System.GetBool(def.Bg);

            clicks[$"mute:{def.Id}"] = () => ToggleMute(def.Mute);
            clicks[$"bg:{def.Id}"]   = () => ToggleBg(def.Bg);

            channels.Add(new(
                def.Id,
                def.Id,
                (int)_gameConfig.System.GetUInt(def.Volume),
                muted,
                (uint)GetVolumeIcon(def.Volume, def.Mute),
                bg,
                (uint)(bg ? FontAwesomeIcon.PlusCircle : FontAwesomeIcon.Minus),
                I18N.Translate(bg ? "Widget.Volume.Tooltip.Bg.On" : "Widget.Volume.Tooltip.Bg.Off"),
                def.Id == "Master" && HasVisibleChannels
            ));
        }

        List<VolumeOption>? options = null;
        if (ShowOptions) {
            options = [];
            foreach (string config in OptionConfigs) {
                options.Add(new(
                    config,
                    I18N.Translate($"Widget.Volume.Option.{config}"),
                    I18N.Has($"Widget.Volume.Option.{config}.Description") ? I18N.Translate($"Widget.Volume.Option.{config}.Description") : null,
                    _gameConfig.System.GetBool(config)
                ));
            }
        }

        return new(Volume: new(presets, presetName, I18N.Translate("Rename"), channels, Math.Clamp(ValueStep, 1, 25), options));
    }

    /// <summary>vol:&lt;channel&gt; (number), opt:&lt;config&gt; (bool), rename (string).</summary>
    internal override bool OnWebUiValue(string path, JsonElement value)
    {
        if (path.StartsWith("vol:", StringComparison.Ordinal) && value.ValueKind == JsonValueKind.Number) {
            string id = path[4..];
            foreach (var def in ChannelDefs) {
                if (def.Id != id) continue;
                SetVolume(def.Volume, def.Mute, Math.Clamp((int)Math.Round(value.GetDouble()), 0, 100));
                return true;
            }

            return false;
        }

        if (path.StartsWith("opt:", StringComparison.Ordinal) && value.ValueKind is JsonValueKind.True or JsonValueKind.False) {
            string config = path[4..];
            if (!OptionConfigs.Contains(config)) return false;
            SetOption(config, value.GetBoolean());
            return true;
        }

        if (path == "rename" && value.ValueKind == JsonValueKind.String) {
            string name = value.GetString()!.Trim();
            return name.Length > 0 && RenameActivePreset(name);
        }

        return false;
    }
}
