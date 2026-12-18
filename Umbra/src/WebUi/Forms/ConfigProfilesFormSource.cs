using System.Text.Json;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiNotification;

namespace Umbra.WebUi.Forms;

/// <summary>
/// The "Config profiles" settings page. Mirrors <c>SettingsWindowConfigProfilesModule</c>: one page per profile
/// (activate, export, import, delete) and a page to create a profile from the current settings.
/// </summary>
internal sealed class ConfigProfilesFormSource : IFormSource
{
    private const string PagePrefix = "profile:";
    private const string FieldCreate = "create";

    public string Id => "profiles";

    public event Action? Changed;

    public ConfigProfilesFormSource()
    {
        ConfigManager.CurrentProfileChanged += OnProfileChanged;
    }

    public void Dispose()
    {
        ConfigManager.CurrentProfileChanged -= OnProfileChanged;
    }

    private void OnProfileChanged(string _) => Changed?.Invoke();

    public FormState Build()
    {
        string active = ConfigManager.GetActiveProfileName();

        List<FormPage> profiles = ConfigManager.GetProfileNames()
            .OrderBy(name => name != active)
            .ThenBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Select(name => BuildProfile(name, active))
            .ToList();

        return new FormState(Id, [
            new FormGroup("profiles", I18N.Translate("Settings.ProfilesModule.Name"), profiles),
            new FormGroup("manage", null, [
                new FormPage("create", I18N.Translate("Settings.ProfilesModule.CreateButton"), [
                    new FormField(FieldCreate, FormFieldKind.Action, I18N.Translate("Settings.ProfilesModule.CreateProfile"),
                        I18N.Translate("Settings.ProfilesModule.Description"), null, true,
                        Actions: [
                            new FormAction("create", I18N.Translate("Settings.ProfilesModule.CreateButton"), "primary",
                                Prompt: I18N.Translate("Settings.ProfilesModule.ProfileName")),
                        ]),
                ]),
            ]),
        ]);
    }

    private static FormPage BuildProfile(string name, string active)
    {
        bool isActive = name == active;
        string field = PagePrefix + name;
        List<FormField> fields = [];

        if (isActive) {
            fields.Add(new FormField(field + "/export", FormFieldKind.Action, I18N.Translate("Settings.ProfilesModule.Btn.Export.Name"),
                I18N.Translate("Settings.ProfilesModule.Btn.Export.Description"), null, true,
                Actions: [new FormAction("export", I18N.Translate("Settings.ProfilesModule.Btn.Export.Name"))]));
        } else {
            fields.Add(new FormField(field + "/activate", FormFieldKind.Action, I18N.Translate("Settings.ProfilesModule.Btn.Activate.Name"),
                I18N.Translate("Settings.ProfilesModule.Btn.Activate.Description"), null, true,
                Actions: [new FormAction("activate", I18N.Translate("Settings.ProfilesModule.Btn.Activate.Name"), "primary")]));
        }

        fields.Add(new FormField(field + "/import", FormFieldKind.Action, I18N.Translate("Settings.ProfilesModule.Btn.Import.Name"),
            $"{I18N.Translate("Settings.ProfilesModule.Btn.Import.Description")}\n{I18N.Translate("Settings.ProfilesModule.ImportProfileConfirmation.Hint")}",
            null, true,
            Actions: [
                new FormAction("import", I18N.Translate("Settings.ProfilesModule.Btn.Import.Name"),
                    Confirm: I18N.Translate("Settings.ProfilesModule.ImportProfileConfirmation.Message", name)),
            ]));

        if (!isActive && name != ConfigManager.DefaultProfileName) {
            fields.Add(new FormField(field + "/delete", FormFieldKind.Action, I18N.Translate("Settings.ProfilesModule.Btn.Delete.Name"),
                I18N.Translate("Settings.ProfilesModule.DeleteProfileConfirmation.Hint"), null, true,
                Actions: [
                    new FormAction("delete", I18N.Translate("Settings.ProfilesModule.Btn.Delete.Name"), "danger",
                        Confirm: I18N.Translate("Settings.ProfilesModule.DeleteProfileConfirmation.Message", name)),
                ]));
        }

        return new FormPage(field, isActive ? $"{name} ✓" : name, fields,
            I18N.Translate("Settings.ProfilesModule.ShareWarning"));
    }

    public bool Set(string fieldId, JsonElement value) => false;

    public bool Reset(string fieldId) => false;

    public bool Invoke(string fieldId, string actionId, string? text)
    {
        if (fieldId == FieldCreate && actionId == "create") return Create(text);
        if (!fieldId.StartsWith(PagePrefix)) return false;

        int slash = fieldId.LastIndexOf('/');
        if (slash <= PagePrefix.Length) return false;

        string name = fieldId[PagePrefix.Length..slash];
        if (!ConfigManager.GetProfileNames().Contains(name)) return false;

        string active = ConfigManager.GetActiveProfileName();

        switch (actionId) {
            case "activate" when name != active:
                ConfigManager.SetProfile(name);
                Notify(true, I18N.Translate("Settings.ProfilesModule.ActivateProfileSuccess.Message", name),
                    I18N.Translate("Settings.ProfilesModule.ActivateProfileSuccess.Title", name));
                Restart();
                return true;

            case "export" when name == active:
                ImGui.SetClipboardText(ConfigManager.ExportProfile());
                Notify(true, I18N.Translate("Settings.ProfilesModule.ExportProfileSuccess.Message", name),
                    I18N.Translate("Settings.ProfilesModule.ExportProfileSuccess.Title"));
                return true;

            case "import":
                bool imported;
                try {
                    imported = ConfigManager.ImportProfile(name, ImGui.GetClipboardText());
                } catch {
                    imported = false;
                }

                if (!imported) {
                    Notify(false, I18N.Translate("Settings.ProfilesModule.ImportProfileFailed.Message"),
                        I18N.Translate("Settings.ProfilesModule.ImportProfileFailed.Title"));
                    return false;
                }

                Notify(true, I18N.Translate("Settings.ProfilesModule.ImportProfileSuccess.Message", name),
                    I18N.Translate("Settings.ProfilesModule.ImportProfileSuccess.Title"));
                Restart();
                return true;

            case "delete" when name != active && name != ConfigManager.DefaultProfileName:
                ConfigManager.DeleteProfile(name);
                Changed?.Invoke();
                return true;
        }

        return false;
    }

    // Like the classic page: creating a profile copies the current settings into it and switches to it.
    private bool Create(string? text)
    {
        string name = (text ?? "").Trim();
        if (name.Length == 0) return false;
        if (ConfigManager.GetProfileNames().Any(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase))) return false;
        if (name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0) return false;

        ConfigManager.SetProfile(name);
        Changed?.Invoke();
        return true;
    }

    private static void Restart()
    {
        Framework.DalamudFramework.RunOnTick(async () => {
            await Task.Delay(1000);
            await Framework.Restart();
        });
    }

    private static void Notify(bool success, string content, string? title = null)
    {
        Framework.Service<INotificationManager>().AddNotification(new() {
            Minimized = false,
            Type      = success ? NotificationType.Success : NotificationType.Error,
            Title     = title,
            Content   = content,
        });
    }
}
