namespace Umbra.Widgets;

internal sealed partial class VolumeWidgetPopup : WidgetPopup
{
    public bool ShowOptions { get; set; }
    public bool ShowBgm     { get; set; } = true;
    public bool ShowSfx     { get; set; } = true;
    public bool ShowVoc     { get; set; } = true;
    public bool ShowAmb     { get; set; } = true;
    public bool ShowSys     { get; set; } = true;
    public bool ShowPerf    { get; set; } = true;
    public bool ShowPresets { get; set; } = true;
    public int  ValueStep   { get; set; } = 1;

    public FontAwesomeIcon UpIcon   { get; set; } = FontAwesomeIcon.VolumeUp;
    public FontAwesomeIcon DownIcon { get; set; } = FontAwesomeIcon.VolumeDown;
    public FontAwesomeIcon OffIcon  { get; set; } = FontAwesomeIcon.VolumeOff;
    public FontAwesomeIcon MuteIcon { get; set; } = FontAwesomeIcon.VolumeMute;

    protected override Node Node { get; } = UmbraDrawing.DocumentFrom("umbra.widgets.popup_volume.xml").RootNode!;

    private readonly List<AudioChannel> _channels   = [];
    private readonly IGameConfig        _gameConfig = Framework.Service<IGameConfig>();

    private bool _isBound;

    /// <summary>The channels: id, volume / mute / "play in background" config names.</summary>
    private static readonly (string Id, string Volume, string Mute, string Bg)[] ChannelDefs = [
        ("Master", "SoundMaster", "IsSndMaster", "IsSoundAlways"),
        ("BGM", "SoundBgm", "IsSndBgm", "IsSoundBgmAlways"),
        ("SFX", "SoundSe", "IsSndSe", "IsSoundSeAlways"),
        ("VOC", "SoundVoice", "IsSndVoice", "IsSoundVoiceAlways"),
        ("AMB", "SoundEnv", "IsSndEnv", "IsSoundEnvAlways"),
        ("SYS", "SoundSystem", "IsSndSystem", "IsSoundSystemAlways"),
        ("PERF", "SoundPerform", "IsSndPerform", "IsSoundPerformAlways"),
    ];

    private static readonly string[] OptionConfigs = ["SoundChocobo", "SoundFieldBattle", "SoundHousing"];

    protected override void OnUpdate()
    {
        if (IsWebUi) return;

        foreach (var channel in _channels) {
            channel.Node.Style.IsVisible = channel.Name switch {
                "BGM"  => ShowBgm,
                "SFX"  => ShowSfx,
                "VOC"  => ShowVoc,
                "AMB"  => ShowAmb,
                "SYS"  => ShowSys,
                "PERF" => ShowPerf,
                _      => channel.Node.Style.IsVisible
            };

            channel.Node.QuerySelector<VerticalSliderNode>(".slider")!.Step = ValueStep;

            channel.Node.QuerySelector(".value")!.NodeValue =
                $"{_gameConfig.System.GetUInt(channel.VolumeConfigName)}%";

            channel.Node.QuerySelector(".mute-button")!.NodeValue =
                GetVolumeIcon(channel.VolumeConfigName, channel.MuteConfigName).ToIconString();

            Node bgBtn = channel.Node.QuerySelector(".bg-button")!;
            bool isBg  = _gameConfig.System.GetBool(channel.BgConfigName);

            bgBtn.NodeValue = isBg ? FontAwesomeIcon.PlusCircle.ToIconString() : FontAwesomeIcon.Minus.ToIconString();
            bgBtn.Tooltip   = I18N.Translate(isBg ? "Widget.Volume.Tooltip.Bg.On" : "Widget.Volume.Tooltip.Bg.Off");

            if (string.Empty == _currentPresetId) {
                Node.QuerySelector(".preset-info")!.Style.IsVisible = false;
            } else {
                Node.QuerySelector(".preset-info")!.Style.IsVisible = true;
                if (_presets.TryGetValue(_currentPresetId, out var preset)) {
                    Node.QuerySelector(".preset-name")!.NodeValue = preset.Name;
                }
            }
        }

        Node.QuerySelector(".separator")!.Style.IsVisible    = HasVisibleChannels;
        Node.QuerySelector(".options-list")!.Style.IsVisible = ShowOptions;

        if (ShowOptions) {
            Node.QuerySelector<CheckboxNode>("#SoundChocobo")!.Value     = _gameConfig.System.GetBool("SoundChocobo");
            Node.QuerySelector<CheckboxNode>("#SoundFieldBattle")!.Value = _gameConfig.System.GetBool("SoundFieldBattle");
            Node.QuerySelector<CheckboxNode>("#SoundHousing")!.Value     = _gameConfig.System.GetBool("SoundHousing");
        }

        Node.QuerySelector(".preset-bar")!.Style.IsVisible = ShowPresets;
    }

    protected override void OnOpen()
    {
        // The WebUI version (VolumeWidgetPopup.WebUi.cs) reads the game config directly: no nodes.
        if (IsWebUi) {
            ForcePresetSync();
            return;
        }

        if (!_isBound) {
            _isBound = true;
            foreach (var def in ChannelDefs) BindChannelWidget(def.Id, def.Volume, def.Mute, def.Bg);

            Node optionsList = Node.QuerySelector(".options-list")!;
            foreach (string option in OptionConfigs) optionsList.AppendChild(CreateToggleOption(option));

            Node.QuerySelector("#btn-rename-preset")!.OnClick += ShowRenamePresetPopup;

            foreach (var preset in Node.QuerySelectorAll(".preset")) {
                preset.OnClick += node => SetActivePreset(node.Id!);
            }
        }

        foreach (var channel in _channels) {
            channel.Node.QuerySelector<VerticalSliderNode>(".slider")!.SetValue(
                (int)_gameConfig.System.GetUInt(channel.VolumeConfigName)
            );
        }
        
        ForcePresetSync();
    }

    protected override void OnClose() { }

    private bool HasVisibleChannels => ShowBgm || ShowSfx || ShowVoc || ShowAmb || ShowSys || ShowPerf;

    private void BindChannelWidget(string id, string volumeConfigName, string muteConfigName, string bgConfigName)
    {
        Node node = Node.QuerySelector($"#{id}")!;

        Node muteButton = node.QuerySelector(".mute-button")!;
        Node bgButton   = node.QuerySelector(".bg-button")!;

        muteButton.OnClick      += _ => ToggleMute(muteConfigName);
        muteButton.OnRightClick += _ => ToggleMute(muteConfigName);
        bgButton.OnClick        += _ => ToggleBg(bgConfigName);
        bgButton.OnRightClick   += _ => ToggleBg(bgConfigName);

        node.QuerySelector<VerticalSliderNode>(".slider")!.OnValueChanged += value => SetVolume(volumeConfigName, muteConfigName, value);

        _channels.Add(
            new() {
                Name             = id,
                VolumeConfigName = volumeConfigName,
                MuteConfigName   = muteConfigName,
                BgConfigName     = bgConfigName,
                Node             = node
            }
        );
    }

    private CheckboxNode CreateToggleOption(string configName)
    {
        CheckboxNode node = new(
            configName,
            _gameConfig.System.GetBool(configName),
            I18N.Translate($"Widget.Volume.Option.{configName}"),
            I18N.Has($"Widget.Volume.Option.{configName}.Description")
                ? I18N.Translate($"Widget.Volume.Option.{configName}.Description")
                : null
        );

        node.OnValueChanged += v => SetOption(configName, v);

        return node;
    }

    // Changes made by the classic nodes and the WebUI version alike.

    private void ToggleMute(string muteConfigName)
    {
        _gameConfig.System.Set(muteConfigName, !_gameConfig.System.GetBool(muteConfigName));
        SetPresetMute(muteConfigName, _gameConfig.System.GetBool(muteConfigName));
    }

    private void ToggleBg(string bgConfigName)
    {
        _gameConfig.System.Set(bgConfigName, !_gameConfig.System.GetBool(bgConfigName));
        SetPresetBg(bgConfigName, _gameConfig.System.GetBool(bgConfigName));
    }

    private void SetVolume(string volumeConfigName, string muteConfigName, int value)
    {
        _gameConfig.System.Set(volumeConfigName, (uint)value);
        SetPresetVolume(volumeConfigName, value);

        if (_gameConfig.System.GetBool(muteConfigName)) {
            _gameConfig.System.Set(muteConfigName, false);
            SetPresetMute(muteConfigName, false);
        }
    }

    private void SetOption(string configName, bool value)
    {
        _gameConfig.System.Set(configName, value);
        SetPresetConfig(configName, value);
    }

    private FontAwesomeIcon GetVolumeIcon(string volumeConfigName, string muteConfigName)
    {
        if (_gameConfig.System.GetBool(muteConfigName)) {
            return MuteIcon;
        }

        return _gameConfig.System.GetUInt(volumeConfigName) switch {
            0    => OffIcon,
            < 50 => DownIcon,
            _    => UpIcon
        };
    }

    private readonly struct AudioChannel
    {
        public string Name             { get; init; }
        public string VolumeConfigName { get; init; }
        public string MuteConfigName   { get; init; }
        public string BgConfigName     { get; init; }
        public Node   Node             { get; init; }
    }
}
