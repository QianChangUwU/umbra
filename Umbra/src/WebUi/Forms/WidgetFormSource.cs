using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using Umbra.Widgets;

namespace Umbra.WebUi.Forms;

/// <summary>
/// The configuration of one toolbar widget instance, laid out like the classic <c>VariablesEditorWindow</c>:
/// one page per category ("General" first), ungrouped fields first, then one section per group.
/// Fields whose <c>DisplayIf</c> is false are left out; the form is rebuilt whenever a value changes.
/// </summary>
internal sealed class WidgetFormSource : IFormSource
{
    private static readonly MethodInfo SetConfigValueMethod =
        typeof(ToolbarWidget).GetMethod(nameof(ToolbarWidget.SetConfigValue))!;

    private static readonly ConcurrentDictionary<Type, MethodInfo> SetConfigValueByType = new();

    public string Id { get; }

    public event Action? Changed;

    private readonly ToolbarWidget _widget;

    public WidgetFormSource(ToolbarWidget widget)
    {
        _widget = widget;
        Id      = $"widget-{widget.Id}";

        _widget.OnConfigValueChanged += OnConfigValueChanged;
    }

    public void Dispose()
    {
        _widget.OnConfigValueChanged -= OnConfigValueChanged;
    }

    private void OnConfigValueChanged(IWidgetConfigVariable _) => Changed?.Invoke();

    public FormState Build()
    {
        string general = I18N.Translate("Widgets.Standard.Config.Category.General");
        var    pages   = new List<(string Name, List<(string Group, IWidgetConfigVariable Var)> Vars)>();

        if (_widget.GetConfigVariableList().Any(v => v.Category == general)) pages.Add((general, []));

        foreach (IWidgetConfigVariable v in _widget.GetConfigVariableList()) {
            if (v.IsHidden || v is not IConfigurableWidgetConfigVariable c) continue;
            if (c.DisplayIf is { } displayIf && !displayIf()) continue;

            string category = string.IsNullOrWhiteSpace(v.Category) ? (pages.FirstOrDefault().Name ?? general) : v.Category;
            int    index    = pages.FindIndex(p => p.Name == category);
            if (index < 0) {
                pages.Add((category, []));
                index = pages.Count - 1;
            }

            pages[index].Vars.Add((string.IsNullOrWhiteSpace(c.Group) ? "" : c.Group!, v));
        }

        var formPages = new List<FormPage>();
        foreach ((string name, var vars) in pages) {
            // Ungrouped first, then groups in the order they first appear (as the classic editor does).
            var ordered = vars.Where(x => x.Group == "").Concat(vars.Where(x => x.Group != "")).ToList();
            var fields  = new List<FormField>();
            foreach ((string group, IWidgetConfigVariable v) in ordered) {
                if (ToField(v, group == "" ? null : group) is { } field) fields.Add(field);
            }

            if (fields.Count > 0) formPages.Add(new FormPage(name, name, fields));
        }

        return new FormState(Id, [new FormGroup("widget", null, formPages)]);
    }

    private static FormField? ToField(IWidgetConfigVariable v, string? section)
    {
        var    c           = (IConfigurableWidgetConfigVariable)v;
        object? def        = (v as IUntypedWidgetConfigVariable)?.GetDefaultValue();
        string label       = c.Name;
        string? desc       = string.IsNullOrWhiteSpace(c.Description) ? null : c.Description;

        FormField Make(FormFieldKind kind, object? value, IReadOnlyList<FormOption>? options = null, float? min = null, float? max = null, int? maxLength = null, bool scripting = false) =>
            new(v.Id, kind, label, desc, value, Equals(value, def), Min: min, Max: max, Step: kind == FormFieldKind.Float ? 0.01f : null,
                Options: options, Section: section, MaxLength: maxLength, Scripting: scripting);

        return v switch {
            BooleanWidgetConfigVariable b    => Make(FormFieldKind.Toggle, b.Value),
            IntegerWidgetConfigVariable i    => Make(FormFieldKind.Integer, i.Value, min: i.MinValue, max: i.MaxValue),
            FloatWidgetConfigVariable f      => Make(FormFieldKind.Float, f.Value, min: f.MinValue, max: f.MaxValue),
            StringWidgetConfigVariable s     => Make(FormFieldKind.Text, s.Value, maxLength: s.MaxLength > 0 ? s.MaxLength : null, scripting: s.SupportsScripting),
            SelectWidgetConfigVariable s     => Make(FormFieldKind.Select, s.Value, s.Options.Select(o => new FormOption(o.Key, o.Value)).ToList()),
            ColorWidgetConfigVariable col    => Make(FormFieldKind.Color, col.Value),
            IconIdWidgetConfigVariable icon  => Make(FormFieldKind.GameIcon, icon.Value),
            FaIconWidgetConfigVariable fa    => Make(FormFieldKind.FaIcon, (uint)fa.Value),
            GameGlyphWidgetConfigVariable gg => Make(FormFieldKind.Glyph, (uint)gg.Value),
            BitmapIconWidgetConfigVariable b => Make(FormFieldKind.BitmapIcon, (uint)b.Value),
            IEnumWidgetConfigVariable        => EnumField(v, Make),
            _                                => null,
        };
    }

    /// <summary>Enum variables become a select whose values are the enum member names, labelled like <c>EnumSelectNode</c>.</summary>
    private static FormField EnumField(IWidgetConfigVariable v, Func<FormFieldKind, object?, IReadOnlyList<FormOption>?, float?, float?, int?, bool, FormField> make)
    {
        Type   enumType = ValueType(v);
        object value    = v.GetType().GetProperty("Value")!.GetValue(v)!;
        object? def     = (v as IUntypedWidgetConfigVariable)?.GetDefaultValue();

        var options = enumType.GetEnumNames().Select(name => {
            FieldInfo field = enumType.GetField(name)!;
            string key      = field.GetCustomAttribute<TranslationKeyAttribute>()?.Key ?? $"Enum.{enumType.Name}.{name}";
            return new FormOption(name, I18N.Has(key) ? I18N.Translate(key) : name);
        }).ToList();

        return make(FormFieldKind.Select, value.ToString(), options, null, null, null, false) with { IsDefault = Equals(value, def) };
    }

    public bool Set(string fieldId, JsonElement value)
    {
        if (!TryFind(fieldId, out IWidgetConfigVariable? v)) return false;

        Type    type = ValueType(v);
        object? converted;
        try {
            converted = Convert(type, value);
        } catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException) {
            return false;
        }

        if (converted is null) return false;
        Apply(v, type, converted);
        return true;
    }

    public bool Reset(string fieldId)
    {
        if (!TryFind(fieldId, out IWidgetConfigVariable? v)) return false;
        if (v is not IUntypedWidgetConfigVariable u || u.GetDefaultValue() is not { } def) return false;

        Apply(v, ValueType(v), def);
        return true;
    }

    /// <summary>Goes through <see cref="ToolbarWidget.SetConfigValue{T}"/> so the value is sanitized, saved and announced.</summary>
    private void Apply(IWidgetConfigVariable v, Type type, object value)
    {
        MethodInfo set = SetConfigValueByType.GetOrAdd(type, t => SetConfigValueMethod.MakeGenericMethod(t));
        set.Invoke(_widget, [v.Id, value]);
    }

    private bool TryFind(string fieldId, out IWidgetConfigVariable v)
    {
        v = _widget.GetConfigVariableList().FirstOrDefault(x => x.Id == fieldId)!;
        return v is not null && !v.IsHidden;
    }

    /// <summary>The <c>T</c> of <c>WidgetConfigVariable&lt;T&gt;</c>.</summary>
    private static Type ValueType(IWidgetConfigVariable v)
    {
        for (Type? t = v.GetType(); t is not null; t = t.BaseType) {
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(WidgetConfigVariable<>)) return t.GetGenericArguments()[0];
        }

        throw new InvalidOperationException($"{v.GetType().Name} is not a WidgetConfigVariable<T>.");
    }

    private static object? Convert(Type type, JsonElement value)
    {
        if (type == typeof(bool)) return value.GetBoolean();
        if (type == typeof(string)) return value.GetString();
        if (type == typeof(int)) return (int)Math.Round(value.GetDouble());
        if (type == typeof(float)) return (float)value.GetDouble();
        if (type == typeof(uint)) return (uint)value.GetInt64();

        if (type.IsEnum) {
            return value.ValueKind == JsonValueKind.String
                ? Enum.Parse(type, value.GetString()!)
                : Enum.ToObject(type, value.GetInt64());
        }

        return null;
    }
}
