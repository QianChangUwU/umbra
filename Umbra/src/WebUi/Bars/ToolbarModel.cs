namespace Umbra.WebUi.Toolbar;

/// <summary>The "Toolbar widgets" settings page: the main toolbar's three columns and every aux bar.</summary>
internal sealed record ToolbarState(
    IReadOnlyList<ToolbarBar> Bars,
    bool                      CanPaste,
    string                    AuxForm,
    string                    ProfilesForm,
    string                    ActiveProfile,
    ToolbarText               Text
);

/// <param name="Aux">An aux bar (its settings are page <see cref="Id"/> of <see cref="ToolbarState.AuxForm"/>).</param>
internal sealed record ToolbarBar(
    string                       Id,
    string                       Name,
    bool                         Enabled,
    bool                         Aux,
    bool                         CanDelete,
    IReadOnlyList<ToolbarColumn> Columns
);

/// <param name="Location">The widget location (panel id) this column stands for.</param>
internal sealed record ToolbarColumn(string Location, string Name, IReadOnlyList<ToolbarWidgetItem> Widgets);

/// <param name="Deprecated">The deprecation message, if the widget type is deprecated.</param>
internal sealed record ToolbarWidgetItem(string Id, string Name, string Type, bool Enabled, bool CanToggle, string? Deprecated);

/// <summary>Translated text for the page. Strings with {0} are formatted by the page.</summary>
internal sealed record ToolbarText(
    string Hint,
    string AddWidget,
    string Paste,
    string ClearColumn,
    string ClearColumnConfirm,
    string Edit,
    string Copy,
    string Delete,
    string DeleteWidgetConfirm,
    string Cancel,
    string CreateBar,
    string DeleteBar,
    string DeleteBarConfirm,
    string ManageProfiles,
    string BrowserTitle,
    string BrowserAdd,
    string BrowserAddNone,
    string ProfilesTitle
);
