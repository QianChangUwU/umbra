using System.Text.Json;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using Umbra.Plugins;
using Umbra.Plugins.Repository;

namespace Umbra.WebUi.Forms;

/// <summary>
/// The "Plugins" settings page. Mirrors <c>SettingsWindowPluginsModule</c> and <c>RepositoryInstallerNode</c>:
/// the warning that has to be accepted first, the installed Umbra plugins (check for updates, delete), and
/// installing from a DLL file or a GitHub repository.
/// </summary>
internal sealed class PluginsFormSource : IFormSource
{
    private const string FieldAccept   = "accept";
    private const string FieldFile     = "install/file";
    private const string FieldRepo     = "install/repository";
    private const string PluginPrefix  = "plugin:";

    private enum RepoStep { Input, Fetching, Confirm, Error }

    // Per-plugin update state, keyed by file path: null = not checked, otherwise a translation key.
    private readonly Dictionary<string, string> _updateState = [];

    private RepoStep                _repoStep = RepoStep.Input;
    private string                  _repoOwner = "";
    private string                  _repoName  = "";
    private PluginFetcher.Release?  _release;
    private FileDialogManager?      _fileDialog;

    public string Id => "plugins";

    public event Action? Changed;

    public PluginsFormSource()
    {
        PluginRepository.EntryAdded   += OnEntryChanged;
        PluginRepository.EntryRemoved += OnEntryChanged;
        ConfigManager.CvarChanged     += OnCvarChanged;
    }

    public void Dispose()
    {
        PluginRepository.EntryAdded   -= OnEntryChanged;
        PluginRepository.EntryRemoved -= OnEntryChanged;
        ConfigManager.CvarChanged     -= OnCvarChanged;
        CloseFileDialog();
    }

    private void OnEntryChanged(PluginEntry _) => Changed?.Invoke();

    private void OnCvarChanged(string id)
    {
        if (id == "CustomPlugins.Enabled") Changed?.Invoke();
    }

    public FormState Build()
    {
        if (!PluginManager.CustomPluginsEnabled) {
            return new FormState(Id, [
                new FormGroup("plugins", null, [
                    new FormPage("warning", I18N.Translate("Settings.PluginsModule.WarningTitle"), [
                        new FormField(FieldAccept, FormFieldKind.Action, I18N.Translate("Settings.PluginsModule.WarningTitle"),
                            I18N.Translate("Settings.PluginsModule.WarningText"), null, true,
                            Actions: [new FormAction("accept", I18N.Translate("Settings.PluginsModule.WarningAccept"), "primary")]),
                    ]),
                ]),
            ]);
        }

        return new FormState(Id, [
            new FormGroup("plugins", null, [
                new FormPage("installed", I18N.Translate("Settings.PluginsModule.InstalledPlugins"), BuildInstalled(),
                    PluginRepository.Entries.Count == 0 ? I18N.Translate("WebUi.Plugins.None") : null),
                new FormPage("install", I18N.Translate("Settings.PluginsModule.InstallPlugin"), BuildInstall()),
            ]),
        ]);
    }

    private List<FormField> BuildInstalled()
    {
        List<FormField> fields = [];

        foreach (PluginEntry entry in PluginRepository.Entries) {
            bool isRepository = entry.Type == PluginEntry.PluginType.Repository;
            bool isLoadError  = !string.IsNullOrEmpty(entry.LoadError);
            bool needsRestart = !PluginManager.IsLoaded(entry) && !isLoadError;

            List<string> lines = [];
            if (!string.IsNullOrWhiteSpace(entry.Description)) lines.Add(entry.Description);
            if (isRepository) lines.Add($"{I18N.Translate("Settings.PluginsModule.Plugin.Repository")}: {entry.RepositoryOwner}/{entry.RepositoryName}");
            lines.Add($"{I18N.Translate("Settings.PluginsModule.Plugin.Version")}: {entry.Version}");
            lines.Add($"{I18N.Translate("Settings.PluginsModule.Plugin.Author")}: {entry.Author}");
            if (isLoadError) lines.Add($"⚠ {entry.LoadError}");
            if (needsRestart) lines.Add($"⚠ {I18N.Translate("Settings.PluginsModule.PluginRestartRequired")}");

            List<FormAction> actions = [];
            if (isRepository) {
                string key = _updateState.GetValueOrDefault(entry.FilePath, "Settings.PluginsModule.Plugin.CheckForUpdates");
                actions.Add(new FormAction("update", I18N.Translate(key)));
            }
            actions.Add(new FormAction("delete", I18N.Translate("Delete"), "danger",
                Confirm: $"{I18N.Translate("Delete")} \"{entry.Name}\"?"));

            string label = (isLoadError ? "⚠ " : needsRestart ? "↻ " : "") + entry.Name;
            fields.Add(new FormField(PluginPrefix + entry.FilePath, FormFieldKind.Action, label,
                string.Join('\n', lines), null, true, Actions: actions));
        }

        return fields;
    }

    private List<FormField> BuildInstall()
    {
        List<FormField> fields = [
            new FormField(FieldFile, FormFieldKind.Action, I18N.Translate("Settings.PluginsModule.InstallFromFile.Title"),
                I18N.Translate("Settings.PluginsModule.InstallFromFile.Description"), null, true,
                Actions: [new FormAction("browse", I18N.Translate("Settings.PluginsModule.InstallFromFile.Browse"))]),
        ];

        string title = I18N.Translate("Settings.PluginsModule.InstallFromRepository.Title");
        string repo  = $"{_repoOwner}/{_repoName}";

        fields.Add(_repoStep switch {
            RepoStep.Fetching => new FormField(FieldRepo, FormFieldKind.Action, title,
                I18N.Translate("Settings.PluginsModule.InstallFromRepository.Fetching"), null, true, Actions: []),
            RepoStep.Error => new FormField(FieldRepo, FormFieldKind.Action,
                I18N.Translate("Settings.PluginsModule.InstallFromRepository.Error.Title"),
                $"{repo}\n{I18N.Translate("Settings.PluginsModule.InstallFromRepository.Error.Description")}", null, true,
                Actions: [new FormAction("cancel", I18N.Translate("Cancel"))]),
            RepoStep.Confirm => new FormField(FieldRepo, FormFieldKind.Action,
                I18N.Translate("Settings.PluginsModule.InstallFromRepository.Confirm.Title"),
                $"{I18N.Translate("Settings.PluginsModule.InstallFromRepository.Confirm.Description")}\n" +
                $"{I18N.Translate("Settings.PluginsModule.Plugin.Repository")}: {repo}\n" +
                $"{I18N.Translate("Settings.PluginsModule.Plugin.Author")}: {_release?.Author.Login}\n" +
                $"{I18N.Translate("Settings.PluginsModule.Plugin.Version")}: {_release?.Name}", null, true,
                Actions: [
                    new FormAction("install", I18N.Translate("Confirm"), "primary"),
                    new FormAction("cancel", I18N.Translate("Cancel")),
                ]),
            _ => new FormField(FieldRepo, FormFieldKind.Action, title,
                I18N.Translate("Settings.PluginsModule.InstallFromRepository.Description"), null, true,
                Actions: [
                    new FormAction("fetch", I18N.Translate("Settings.PluginsModule.InstallFromRepository.AddRepository"), "primary",
                        Prompt: $"{I18N.Translate("Settings.PluginsModule.InstallFromRepository.Author")}/{I18N.Translate("Settings.PluginsModule.InstallFromRepository.Repository")}"),
                ]),
        });

        return fields;
    }

    public bool Set(string fieldId, JsonElement value) => false;

    public bool Reset(string fieldId) => false;

    public bool Invoke(string fieldId, string actionId, string? text)
    {
        switch (fieldId, actionId) {
            case (FieldAccept, "accept"):
                ConfigManager.Set("CustomPlugins.Enabled", true);
                Changed?.Invoke();
                return true;

            case (FieldFile, "browse"):
                OpenFileDialog();
                return true;

            case (FieldRepo, "fetch"):
                return StartFetch(text);

            case (FieldRepo, "install"):
                _ = Install();
                return true;

            case (FieldRepo, "cancel"):
                _repoStep = RepoStep.Input;
                _release  = null;
                Changed?.Invoke();
                return true;
        }

        if (!fieldId.StartsWith(PluginPrefix)) return false;

        PluginEntry? entry = PluginRepository.Entries.FirstOrDefault(e => e.FilePath == fieldId[PluginPrefix.Length..]);
        if (entry is null) return false;

        switch (actionId) {
            case "delete":
                PluginRepository.RemoveEntry(entry);
                return true;
            case "update" when entry.Type == PluginEntry.PluginType.Repository && !_updateState.ContainsKey(entry.FilePath):
                _ = CheckForUpdate(entry);
                return true;
        }

        return false;
    }

    // Same as the classic button: check, then download and install a newer release right away.
    private async Task CheckForUpdate(PluginEntry entry)
    {
        SetUpdateState(entry, "Settings.PluginsModule.Plugin.Updating");

        try {
            var (result, release) = await PluginFetcher.Fetch(entry.RepositoryOwner, entry.RepositoryName);

            if (result != PluginFetcher.FetchResult.NewerVersionAvailable) {
                SetUpdateState(entry, result == PluginFetcher.FetchResult.Error
                    ? "Settings.PluginsModule.InstallFromRepository.Error.Title"
                    : "Settings.PluginsModule.Plugin.UpToDate");
                return;
            }

            foreach (PluginEntry updated in await PluginFetcher.DownloadRelease(entry.RepositoryOwner, entry.RepositoryName, release!.Value)) {
                PluginRepository.AddUpdatedEntry(updated);
            }

            _updateState.Remove(entry.FilePath);
            Changed?.Invoke();
        } catch (Exception e) {
            Logger.Error($"[WebUI] Plugin update failed: {e.Message}");
            SetUpdateState(entry, "Settings.PluginsModule.InstallFromRepository.Error.Title");
        }
    }

    private void SetUpdateState(PluginEntry entry, string key)
    {
        _updateState[entry.FilePath] = key;
        Changed?.Invoke();
    }

    private bool StartFetch(string? text)
    {
        // "owner/repository", or just "repository" for the classic default owner.
        string[] parts = (text ?? "").Trim().Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length is < 1 or > 2) return false;

        _repoOwner = parts.Length == 2 ? parts[0] : "una-xiv";
        _repoName  = parts[^1];

        if (PluginRepository.FindEntryFromRepository(_repoOwner, _repoName) is not null) return false;

        _ = Fetch();
        return true;
    }

    private async Task Fetch()
    {
        _repoStep = RepoStep.Fetching;
        Changed?.Invoke();

        try {
            var (result, release) = await PluginFetcher.Fetch(_repoOwner, _repoName);
            _release  = result == PluginFetcher.FetchResult.NewerVersionAvailable ? release : null;
            _repoStep = _release is null ? RepoStep.Error : RepoStep.Confirm;
        } catch (Exception e) {
            Logger.Error($"[WebUI] Plugin fetch failed: {e.Message}");
            _repoStep = RepoStep.Error;
        }

        Changed?.Invoke();
    }

    private async Task Install()
    {
        if (_release is null) return;

        _repoStep = RepoStep.Fetching;
        Changed?.Invoke();

        try {
            List<PluginEntry> entries = await PluginFetcher.DownloadRelease(_repoOwner, _repoName, _release.Value);
            foreach (PluginEntry entry in entries) PluginRepository.AddEntry(entry);
            _repoStep = entries.Count == 0 ? RepoStep.Error : RepoStep.Input;
        } catch (Exception e) {
            Logger.Error($"[WebUI] Plugin install failed: {e.Message}");
            _repoStep = RepoStep.Error;
        }

        _release = null;
        Changed?.Invoke();
    }

    // The file dialog is ImGui (Dalamud's), drawn on top of the game while it is open, like the classic page.
    private void OpenFileDialog()
    {
        if (_fileDialog is not null) return;

        _fileDialog = new FileDialogManager();
        _fileDialog.OpenFileDialog(
            "Open Umbra Plugin File",
            ".dll",
            (isOk, fileNames) => {
                CloseFileDialog();
                if (isOk && fileNames.Count > 0) PluginRepository.AddEntry(PluginEntry.FromFile(fileNames[0]));
            },
            1,
            startPath: Framework.DalamudPlugin.AssemblyLocation.Directory!.FullName
        );

        Framework.DalamudPlugin.UiBuilder.Draw += DrawFileDialog;
    }

    private void CloseFileDialog()
    {
        if (_fileDialog is null) return;
        _fileDialog = null;
        Framework.DalamudPlugin.UiBuilder.Draw -= DrawFileDialog;
    }

    private void DrawFileDialog()
    {
        if (_fileDialog is null) return;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(4));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 8);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1);
        ImGui.PushStyleColor(ImGuiCol.Border, Color.GetNamedColor("Window.Border"));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Color.GetNamedColor("Window.Background"));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Color.GetNamedColor("Window.BackgroundLight"));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Color.GetNamedColor("Input.Background"));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, Color.GetNamedColor("Input.BackgroundHover"));
        ImGui.PushStyleColor(ImGuiCol.Text, Color.GetNamedColor("Input.Text"));

        try {
            _fileDialog.Draw();
        } catch (Exception e) {
            Logger.Error($"[WebUI] File dialog failed: {e.Message}");
            CloseFileDialog();
        }

        ImGui.PopStyleColor(6);
        ImGui.PopStyleVar(4);
    }
}
