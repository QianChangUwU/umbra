using System.Text.Json;
using Dalamud.Plugin.Services;
using ClassJob = Lumina.Excel.Sheets.ClassJob;
using Umbra.Widgets.System;

namespace Umbra.WebUi.Forms;

/// <summary>
/// Toolbar profiles, shown as a dialog over the toolbar widgets page. Mirrors <c>ToolbarProfileManagerWindow</c>:
/// one page per profile (activate, export, delete), a page to create one (blank, copy of the active profile, from
/// the clipboard) and the job association page (switch profiles by job).
/// </summary>
internal sealed class ToolbarProfilesFormSource : IFormSource
{
    private const string PagePrefix   = "profile:";
    private const string JobPrefix    = "job:";
    private const string FieldCreate  = "create";
    private const string FieldUseJobs = "useJobs";
    private const int    MaxNameLength = 24; // As in the classic window.

    public string Id => "toolbarProfiles";

    public event Action? Changed;

    private WidgetManager Manager { get; } = Framework.Service<WidgetManager>();

    // ClassJob rows grouped by category, sorted by name like the classic window. They never change.
    private static List<(string Category, List<(byte Id, string Name)> Jobs)>? _jobs;

    public ToolbarProfilesFormSource()
    {
        Manager.ProfileCreated       += OnProfilesChanged;
        Manager.ProfileRemoved       += OnProfilesChanged;
        Manager.ActiveProfileChanged += OnProfilesChanged;
    }

    public void Dispose()
    {
        Manager.ProfileCreated       -= OnProfilesChanged;
        Manager.ProfileRemoved       -= OnProfilesChanged;
        Manager.ActiveProfileChanged -= OnProfilesChanged;
    }

    private void OnProfilesChanged(string _) => Changed?.Invoke();

    public FormState Build()
    {
        string active = Manager.GetActiveProfileName();

        List<FormPage> profiles = Manager.GetProfileNames()
            .OrderBy(name => name != active)
            .ThenBy(name => name != "Default")
            .ThenBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Select(name => BuildProfile(name, active))
            .ToList();

        return new FormState(Id, [
            new FormGroup("profiles", I18N.Translate("ToolbarProfilesWindow.Title"), profiles),
            new FormGroup("manage", null, [BuildCreate(active), BuildJobs()]),
        ]);
    }

    private FormPage BuildProfile(string name, string active)
    {
        bool            isActive = name == active;
        string          field    = PagePrefix + name;
        List<FormField> fields   = [];

        if (isActive) {
            fields.Add(new FormField(field + "/export", FormFieldKind.Action, I18N.Translate("ToolbarProfilesWindow.ExportToClipboard"),
                null, null, true, Actions: [new FormAction("export", I18N.Translate("ToolbarProfilesWindow.ExportToClipboard"))]));
        } else {
            fields.Add(new FormField(field + "/activate", FormFieldKind.Action, I18N.Translate("Settings.ProfilesModule.Btn.Activate.Name"),
                null, null, true, Actions: [new FormAction("activate", I18N.Translate("Settings.ProfilesModule.Btn.Activate.Name"), "primary")]));
        }

        if (Manager.CanDeleteProfile(name)) {
            fields.Add(new FormField(field + "/delete", FormFieldKind.Action, I18N.Translate("ToolbarProfilesWindow.DeleteProfile"),
                null, null, true, Actions: [
                    new FormAction("delete", I18N.Translate("ToolbarProfilesWindow.DeleteProfile"), "danger",
                        Confirm: I18N.Translate("ConfirmationDialog.DeleteProfile.Message", name)),
                ]));
        }

        return new FormPage(field, isActive ? $"{name} ✓" : name, fields, JobWarning());
    }

    private static FormPage BuildCreate(string active)
    {
        string prompt = I18N.Translate("ToolbarProfilesWindow.CreateProfileInput.Name");

        return new FormPage("create", I18N.Translate("ToolbarProfilesWindow.CreateProfile"), [
            new FormField(FieldCreate, FormFieldKind.Action, I18N.Translate("ToolbarProfilesWindow.CreateProfile"),
                I18N.Translate("ToolbarProfilesWindow.CreateProfileInput.Description"), null, true,
                Actions: [
                    new FormAction("blank", I18N.Translate("ToolbarProfilesWindow.CreateProfileButton.Blank"), "primary", Prompt: prompt),
                    // The classic button always says "Default" but copies the active profile; name the one it copies.
                    new FormAction("copy", I18N.Translate("ToolbarProfilesWindow.CreateProfileButton.CopyOf", active), Prompt: prompt),
                    new FormAction("clipboard", I18N.Translate("ToolbarProfilesWindow.CreateProfileButton.Clipboard"), Prompt: prompt),
                ]),
        ], JobWarning());
    }

    private FormPage BuildJobs()
    {
        bool enabled = WidgetManager.UseJobAssociatedProfiles;

        List<FormField> fields = [
            new(FieldUseJobs, FormFieldKind.Toggle, I18N.Translate("ToolbarProfilesWindow.UseJobAssociatedProfiles.Name"),
                I18N.Translate("ToolbarProfilesWindow.UseJobAssociatedProfiles.Description"), enabled, !enabled),
        ];

        // Like the classic window: the per-job choices only show while the option is on.
        if (enabled) {
            List<FormOption> options = Manager.GetProfileNames().Select(p => new FormOption(p, p)).ToList();

            foreach (var (category, jobs) in Jobs()) {
                foreach (var (id, name) in jobs) {
                    string value = Manager.GetProfileNameForJobId(id);
                    fields.Add(new FormField(JobPrefix + id, FormFieldKind.Select, name, null, value, value == "Default",
                        Options: options, Section: category));
                }
            }
        }

        return new FormPage("jobs", I18N.Translate("ToolbarProfilesWindow.UseJobAssociatedProfiles.Name"), fields);
    }

    /// <summary>With job association on, activating a profile only changes the current job's profile.</summary>
    private static string? JobWarning()
    {
        if (!WidgetManager.UseJobAssociatedProfiles) return null;

        var player = Framework.Service<IPlayer>();
        return "⚠ " + I18N.Translate("ToolbarProfilesWindow.JobAssociationWarning", player.GetJobInfo(player.JobId).Name);
    }

    private static List<(string Category, List<(byte Id, string Name)> Jobs)> Jobs()
    {
        return _jobs ??= Framework.Service<IDataManager>().GetExcelSheet<ClassJob>()
            .Where(job => job.RowId != 0 && job.Abbreviation.ToString() != "ADV")
            .GroupBy(job => job.ClassJobCategory.RowId)
            .Select(g => (
                g.First().ClassJobCategory.Value.Name.ExtractText(),
                g.Select(job => ((byte)job.RowId, job.Name.ExtractText()))
                    .OrderBy(j => j.Item2, StringComparer.Ordinal)
                    .ToList()
            ))
            .ToList();
    }

    public bool Set(string fieldId, JsonElement value)
    {
        if (fieldId == FieldUseJobs && value.ValueKind is JsonValueKind.True or JsonValueKind.False) {
            SetUseJobs(value.GetBoolean());
            return true;
        }

        if (fieldId.StartsWith(JobPrefix) && byte.TryParse(fieldId[JobPrefix.Length..], out byte job)
            && value.GetString() is { } profile && Manager.ProfileExists(profile)) {
            Manager.SetProfileNameForJob(job, profile);
            Changed?.Invoke();
            return true;
        }

        return false;
    }

    public bool Reset(string fieldId)
    {
        if (fieldId == FieldUseJobs) {
            SetUseJobs(false);
            return true;
        }

        if (fieldId.StartsWith(JobPrefix) && byte.TryParse(fieldId[JobPrefix.Length..], out byte job)) {
            Manager.SetProfileNameForJob(job, "Default");
            Changed?.Invoke();
            return true;
        }

        return false;
    }

    private void SetUseJobs(bool state)
    {
        // The classic window sets both: the config variable and the static it is bound to.
        ConfigManager.Set("Toolbar.UseJobAssociatedProfiles", state);
        WidgetManager.UseJobAssociatedProfiles = state;
        Changed?.Invoke();
    }

    public bool Invoke(string fieldId, string actionId, string? text)
    {
        if (fieldId == FieldCreate) return Create(actionId, text);
        if (!fieldId.StartsWith(PagePrefix)) return false;

        int slash = fieldId.LastIndexOf('/');
        if (slash <= PagePrefix.Length) return false;

        string name = fieldId[PagePrefix.Length..slash];
        if (!Manager.ProfileExists(name)) return false;

        switch (actionId) {
            case "activate":
                Manager.ActivateProfile(name);
                return true;
            case "export" when name == Manager.GetActiveProfileName():
                Manager.ExportProfileToClipboard();
                return true;
            case "delete" when Manager.CanDeleteProfile(name):
                Manager.DeleteProfile(name);
                return true;
        }

        return false;
    }

    private bool Create(string actionId, string? text)
    {
        string name = (text ?? "").Trim();
        if (name.Length == 0 || name.Length > MaxNameLength || Manager.ProfileExists(name)) return false;

        switch (actionId) {
            case "blank":     Manager.CreateBlankProfile(name); break;
            case "copy":      Manager.CreateCopiedProfile(name); break;
            case "clipboard": Manager.CreateProfileFromClipboard(name); break;
            default:          return false;
        }

        return true;
    }
}
