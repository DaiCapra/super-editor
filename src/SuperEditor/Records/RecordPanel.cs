using System.Text.Json;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Properties;

namespace SuperEditor.Records;

/// <summary>
/// The selected record as a form, along the right of the window where an entity's properties are while the scene shows.
/// It changes nothing itself. Each edit is one command, as <see cref="RecordEdits"/> says.
/// </summary>
public sealed record RecordPanel(RecordSession Records, RecordEdits Edits) : UiView
{
    protected override UiView Build()
    {
        Use(() => Records.Revision);
        return PropertiesPanel.Framed(Content(), Environment.Theme.Colors);
    }

    private UiView Content()
    {
        if (Records.Open is not { } open)
        {
            return PropertiesPanel.Note("Nothing is selected.").Padding(PropertiesPanel.Inset).Id("record-note");
        }

        var content = new VStack(HorizontalAlignment.Leading, 0f)
        {
            PropertiesPanel.Part(new VStack(HorizontalAlignment.Leading, 3f)
            {
                new Text(open.Record.Id).FontSize(15f).Weight(FontWeight.SemiBold).LineLimit(2).Id("record-id"),
                PropertiesPanel.Note(open.Record.File).LineLimit(2).Id("record-file"),
            }),
            new Divider(),
        };
        content.Add(PropertiesPanel.Part(open is { Problem: null, Schema: { } schema }
            ? new RecordForm(Edits, schema, open.Values)
            : new Text(open.Problem ?? "").FontSize(12f).Foreground(Environment.Theme.Colors.Warning).Id("record-problem")));

        // Another record's fields are other fields, with nothing left in them of what was typed for this one.
        return new ScrollView { content }
            .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
            .Id(open.Record.File);
    }
}

/// <summary>
/// The fields of an object, one row each in the schema's order. After them comes what the file has that the schema
/// doesn't, so nothing in a file is invisible.
/// </summary>
/// <param name="Holder">The path of the field the object is in, or null for the record itself.</param>
internal sealed record RecordForm(RecordEdits Edits, FieldSchema Schema, JsonElement Values, string? Holder = null) : UiView
{
    /// <summary>The keys that are the record's own and no field: what it's called, which shows over the form, and its schema.</summary>
    private static readonly string[] NotFields = ["id", "$schema"];

    protected override UiView Build()
    {
        var form = new VStack(HorizontalAlignment.Leading, 6f);
        foreach (string name in Schema.Names.Where(IsShown))
        {
            if (Schema.Field(name) is { } schema)
            {
                JsonElement? set = Values.TryGetProperty(name, out var value) ? value : null;
                var field = new FormField(PathOf(name), schema.Title ?? Spoken(name), schema, set, Schema.Requires(name));

                // A dot goes between the names of a path, so a command can't reach a field with one in its own.
                form.Add(new RecordFieldRow(Edits, field, CanSet: !name.Contains('.')).Id("field:" + field.Path));
            }
        }

        foreach (string name in Values.EnumerateObject().Select(member => member.Name).Distinct().Where(IsShown).Except(Schema.Names))
        {
            form.Add(new RawField(name, Values.GetProperty(name)).Id("field:" + PathOf(name)));
        }

        return form;
    }

    /// <summary>A field's name as a person would write it, such as <c>Upgrades to</c> for <c>upgradesTo</c>.</summary>
    internal static string Spoken(string name)
    {
        var words = new System.Text.StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            bool starts = i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]);
            words.Append(starts ? " " : "").Append(i == 0 ? char.ToUpperInvariant(name[i]) : starts ? char.ToLowerInvariant(name[i]) : name[i]);
        }

        return words.ToString();
    }

    private bool IsShown(string name) => Holder is not null || !NotFields.Contains(name);

    private string PathOf(string name) => Holder is null ? name : $"{Holder}.{name}";
}

/// <summary>
/// One field: its label, what it's edited with and, when the file has a value it can do without, a button that takes
/// that out. A default is quieter than a value the file has. Under it is why the last edit came to nothing.
/// </summary>
public sealed record RecordFieldRow(RecordEdits Edits, FormField Field, bool CanSet) : UiView
{
    public const float LabelWidth = 92f;

    private const float ResetWidth = 16f;
    private const float TipWidth = 260f;

    /// <summary>How see-through a control is while it shows a default.</summary>
    private const float Quiet = 0.55f;

    /// <summary>The id of the button that puts a field back to its default.</summary>
    public static string ResetId(string path) => "reset:" + path;

    protected override UiView Build()
    {
        string? refused = Use(() => Edits.Refused(Field.Path));
        bool typed = Use(() => Edits.Typed(Field.Path) is not null);
        var theme = Environment.Theme;
        bool nested = CanSet && Field.Value is { ValueKind: JsonValueKind.Object } && Field.Schema.Names.Count > 0;
        var editor = CanSet && !nested ? FieldEditors.For(Field.Schema) : null;

        UiView control = nested ? new Spacer()
            : editor is null ? RawField.Value(Field.Value)
            : editor.Of(Field, Edits).Opacity(Field.Set is null && !typed ? Quiet : 1f);
        var line = new HStack(VerticalAlignment.Center, 6f)
        {
            Label(),
            control.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
            Reset(),
        };

        var row = new VStack(HorizontalAlignment.Leading, 4f) { line.Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity) };
        if (nested)
        {
            row.Add(new RecordForm(Edits, Field.Schema, Field.Value!.Value, Field.Path).Padding(0f, 0f, 0f, 10f));
        }

        if ((refused ?? (Field.Required && Field.Set is null ? "This has no default, so it has to be set." : null)) is { } problem)
        {
            row.Add(new Text(problem).FontSize(12f).Foreground(theme.Colors.Destructive).Id("refused:" + Field.Path));
        }

        return row;
    }

    private UiView Label()
    {
        var label = new Text(Field.Label).FontSize(12f).Foreground(Tone.Muted).LineLimit(1).Frame(width: LabelWidth, alignment: Alignment.Leading);
        return About() is { } about ? label.Tooltip(EditorLook.Tip(about, Environment.Theme.Colors, TipWidth)) : label;
    }

    /// <summary>What the schema says about the field in words, or null when that's nothing.</summary>
    private string? About()
    {
        string unit = Field.Schema.Unit is { } measured ? " " + measured : "";
        string? limits = (FieldLook.Number(Field.Schema.Minimum), FieldLook.Number(Field.Schema.Maximum)) switch
        {
            ({ } least, { } most) => $"From {least} to {most}{unit}.",
            ({ } least, null) => $"At least {least}{unit}.",
            (null, { } most) => $"At most {most}{unit}.",
            _ => null,
        };
        string? normal = Field.Schema.Default is { ValueKind: not JsonValueKind.Null } value ? $"Default: {JsonValues.OneLine(value)}" : null;
        string about = string.Join('\n', new[] { Field.Schema.Description, limits, normal }.OfType<string>());
        return about.Length > 0 ? about : null;
    }

    /// <summary>The button that takes the value out, or its room when there's nothing to take, so the rows line up.</summary>
    private UiView Reset()
    {
        if (!CanSet || Field.Required || Field.Set is null)
        {
            return new VStack().Frame(width: ResetWidth);
        }

        var colors = Environment.Theme.Colors;
        return new Pressable(
            look => new Icon(IconName.Close)
                .FontSize(10f)
                .Foreground(look.Hovered ? colors.Foreground : colors.MutedForeground)
                .Frame(ResetWidth, FieldLook.Height),
            () => Edits.Reset(Field))
        {
            Focusable = false,
        }
        .Semantics(UiRole.Button, $"Reset {Field.Label}")
        .Tooltip(EditorLook.Tip("Reset to the default", colors))
        .Id(ResetId(Field.Path));
    }
}

/// <summary>A value there's nothing to edit it with: its name, and the value as the file has it, on one line.</summary>
internal sealed record RawField(string Name, JsonElement Set) : UiView
{
    /// <summary>How much of a value is laid out. No more than this fits on the line, and a value can be a whole level.</summary>
    private const int LongestValue = 100;

    /// <summary>A value on one line, or a word for none.</summary>
    public static UiView Value(JsonElement? value)
    {
        string text = value is null or { ValueKind: JsonValueKind.Null } ? FieldLook.None : JsonValues.OneLine(value.Value);
        return new Text(text.Length > LongestValue ? text[..LongestValue] : text).FontSize(12f).Foreground(Tone.Muted).LineLimit(1);
    }

    protected override UiView Build() => new HStack(VerticalAlignment.Center, 6f)
    {
        new Text(Name).FontSize(12f).Foreground(Tone.Muted).LineLimit(1).Frame(width: RecordFieldRow.LabelWidth, alignment: Alignment.Leading),
        Value(Set),
    }
    .Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);
}
