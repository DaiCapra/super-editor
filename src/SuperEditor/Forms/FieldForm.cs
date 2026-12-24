using System.Text;
using System.Text.Json;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>
/// The fields of an object, one row each in the schema's order, and then the ones that go under a heading. A field that
/// doesn't apply is left out. After them comes what the file has that the schema doesn't, and the values of the fields
/// that were left out, so nothing in a file is invisible.
/// </summary>
/// <param name="Holder">The field the object is in, or null for a record itself.</param>
/// <param name="Of">What the record is when it isn't the one the form is of, but one that shows inside that.</param>
internal sealed record FieldForm(FieldEdits Edits, FieldSchema Schema, JsonElement Values, FormLook Look, FormField? Holder = null, FieldTarget? Of = null) : UiView
{
    /// <summary>The keys that are a record's own and no field: what it's called, which shows over the form, and its schema.</summary>
    private static readonly string[] NotFields = ["id", "$schema"];

    /// <summary>The id of the line over the fields that have a value and don't apply.</summary>
    private const string UnusedId = "unused";

    protected override UiView Build()
    {
        var form = new VStack(HorizontalAlignment.Leading, 6f);
        var groups = new List<(string Name, List<(FormField Field, UiView Row)> Fields)>();
        var unused = new List<UiView>();
        foreach (string name in Schema.Names.Where(IsShown))
        {
            if (Schema.Field(name) is { } schema)
            {
                JsonElement? set = Values.TryGetProperty(name, out var value) ? value : null;

                // No command names a field inside an item of a list, so that's a part as the item is.
                var part = Holder is { Part: not null } ? new FieldPart(Holder, name) : null;
                bool mixed = part is null && Edits.Mixed(PathOf(name));
                var field = new FormField(PathOf(name), LabelOf(name, schema), schema, set, Schema.Requires(name), part) { Mixed = mixed, Of = Holder?.Target ?? Of };

                // A dot goes between the names of a path, so a command can't reach a field with one in its own.
                bool canSet = part is not null || !name.Contains('.');
                bool applies = DecidedByMixed(field) || Applies(field, Schema, Values);
                var row = new FieldRow(Edits, field, Look, canSet && applies, CanClear: canSet && !field.Required && (mixed || set is not null)).Id(FieldLook.RowId(field.Path));
                if (!applies)
                {
                    if (mixed || set is not null)
                    {
                        unused.Add(row);
                    }
                }
                else if (schema.Group is { } group)
                {
                    int at = groups.FindIndex(known => known.Name == group);
                    if (at < 0)
                    {
                        at = groups.Count;
                        groups.Add((group, []));
                    }

                    groups[at].Fields.Add((field, row));
                }
                else
                {
                    form.Add(row);
                }
            }
        }

        foreach (var (name, fields) in groups)
        {
            form.Add(new FieldGroup(
                Edits,
                name,
                PathOf("/" + name),
                [.. fields.Select(field => field.Row)],
                [.. fields.Select(field => field.Field.Path)],
                fields.Any(field => field.Field is { Required: true, Set: null, Mixed: false })));
        }

        foreach (string name in Values.EnumerateObject().Select(member => member.Name).Distinct().Where(IsShown).Except(Schema.Names))
        {
            form.Add(new RawField(name, Values.GetProperty(name), Look).Id(FieldLook.RowId(PathOf(name))));
        }

        if (unused.Count > 0)
        {
            form.Add(new Text("Set in the file, but these don't apply now.").FontSize(12f).Foreground(Tone.Muted).Id((Holder?.Path ?? Of?.Prefix) is { } inside ? $"{UnusedId}:{inside}" : UnusedId));
            foreach (var row in unused)
            {
                form.Add(row);
            }
        }

        return form;
    }

    /// <summary>
    /// Whether a field means something with what the others are now. While there's no telling, it does, and one that has
    /// to be set always does.
    /// </summary>
    /// <param name="holder">The schema of the object the field is in.</param>
    /// <param name="values">What that object has.</param>
    internal static bool Applies(FormField field, FieldSchema holder, JsonElement values)
    {
        if (field.Required || field.Schema.ShowIf is not { } condition)
        {
            return true;
        }

        var value = values.TryGetProperty(condition.Field, out var set) ? set : holder.Field(condition.Field)?.Default;
        return value is null || condition.Holds(value.Value);
    }

    /// <summary>Whether what says if a field applies differs between the things the form is of.</summary>
    private bool DecidedByMixed(FormField field) =>
        field.Schema.ShowIf is { } condition && Holder is not { Part: not null } && Edits.Mixed(PathOf(condition.Field));

    /// <summary>What a person reads for a field.</summary>
    internal static string LabelOf(string name, FieldSchema schema) => schema.Title ?? Spoken(name);

    /// <summary>A field's name as a person would write it, such as <c>Upgrades to</c> for <c>upgradesTo</c>.</summary>
    internal static string Spoken(string name)
    {
        var words = new StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            bool starts = i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]);
            words.Append(starts ? " " : "").Append(i == 0 ? char.ToUpperInvariant(name[i]) : starts ? char.ToLowerInvariant(name[i]) : name[i]);
        }

        return words.ToString();
    }

    private bool IsShown(string name) => Holder is not null || !NotFields.Contains(name);

    private string PathOf(string name) => Holder is null ? Of?.Prefix + name : $"{Holder.Path}.{name}";
}

/// <summary>
/// One field, or one item of a list: its label, what it's edited with and, when there's a value it can do without, a
/// button that takes that out. A default is quieter than a value the file has. Under it is why the last edit came to
/// nothing.
/// </summary>
/// <param name="CanSet">Whether there's a way to change it at all.</param>
/// <param name="CanClear">Whether it has a value that can be taken out.</param>
public sealed record FieldRow(FieldEdits Edits, FormField Field, FormLook Look, bool CanSet, bool CanClear) : UiView
{
    private const float TipWidth = 260f;

    /// <summary>How far what's inside a field is moved in from its label.</summary>
    private const float Indent = 10f;

    /// <summary>How see-through a control is while it shows a default.</summary>
    internal const float Quiet = 0.55f;

    /// <summary>Whether it's an item of a list, which is known by its place and has no name.</summary>
    private bool IsItem => Field.Part is { Key: null };

    /// <summary>The id of the button that puts a field back to its default, or takes an item out of its list.</summary>
    public static string ResetId(string path) => "reset:" + path;

    protected override UiView Build()
    {
        string? refused = Use(() => Edits.Refused(Field.Path));
        bool typed = Use(() => Edits.Typed(Field.Path) is not null);
        string? inside = Use(() => Edits.RefusedIn([Field.Path]));
        var editor = CanSet ? FieldEditors.For(Field.Schema) : null;
        bool startsFolded = editor?.StartsFolded == true;
        bool folds = Use(() => startsFolded ? !Edits.Unfolded(Field) : Edits.Folded(Field.Path));

        // The record that the field names is made, changed and removed without the field changing.
        Use(() => startsFolded ? Edits.References : 0);
        if (Field.Mixed && editor?.EditsMixed != true)
        {
            // Its parts can't be shown, and adding one would replace what each of them has.
            editor = null;
        }

        float opacity = editor?.ShowsValue(Field) == true && Field.Set is null && !typed ? Quiet : 1f;
        var control = editor?.Of(Field, Edits, Look).Opacity(opacity) ?? (Field.Mixed ? FieldLook.Mixed() : RawField.Value(Field.Value));
        var under = editor?.Under(Field, Edits, Look);

        // What an item is shows as its fields, and folding one would fold them all.
        bool canFold = under is not null && editor!.Folds && (!IsItem || startsFolded);
        if (canFold && folds)
        {
            // The whole of it on one line says more than how many there are, and what's wrong in it is said here too.
            control = startsFolded ? control : RawField.Value(Field.Value);
            under = null;
            refused = inside;
        }

        var line = new HStack(VerticalAlignment.Center, 6f)
        {
            // An item with nothing under it has the whole line, as its place in the list says which it is.
            IsItem && canFold ? Opener(folds) : IsItem && under is null ? null : Label(canFold, folds),
            control.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
            new ClearButton(Edits, Field, CanClear),
        };

        var row = new VStack(HorizontalAlignment.Leading, 4f) { line.Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity) };
        if (under is not null)
        {
            row.Add(under.Opacity(startsFolded ? 1f : opacity).Padding(0f, 0f, 0f, Indent));
        }

        if ((refused ?? (Field.Required && Field.Set is null && !Field.Mixed ? "This has no default, so it has to be set." : null)) is { } problem)
        {
            row.Add(new Text(problem).FontSize(12f).Foreground(Environment.Theme.Colors.Destructive).Id("refused:" + Field.Path));
        }

        return row;
    }

    /// <summary>The id of the label that folds a field away.</summary>
    public static string FoldId(string path) => "fold:" + path;

    private void Fold()
    {
        if (FieldEditors.For(Field.Schema)!.StartsFolded)
        {
            Edits.Unfold(Field);
        }
        else
        {
            Edits.Fold(Field.Path);
        }
    }

    /// <summary>The arrow alone, for an item of a list, which has no name to click.</summary>
    private UiView Opener(bool folded) =>
        new FoldButton(Field.Label, folded, Fold, look => FoldButton.Arrow(folded, look, Environment.Theme.Colors)).Id(FoldId(Field.Path));

    private UiView Label(bool canFold, bool folded)
    {
        var name = new Text(Field.Label).FontSize(12f).Foreground(Tone.Muted).LineLimit(1);
        var label = canFold
            ? new FoldButton(Field.Label, folded, Fold, look => new HStack(VerticalAlignment.Center, 4f)
            {
                name,
                FoldButton.Arrow(folded, look, Environment.Theme.Colors),
            }
            .Frame(width: Look.LabelWidth, height: FieldLook.Height, alignment: Alignment.Leading)).Id(FoldId(Field.Path))
            : name.Frame(width: Look.LabelWidth, alignment: Alignment.Leading);
        return About(Field) is { } about ? label.Tooltip(EditorLook.Tip(about, Environment.Theme.Colors, TipWidth)) : label;
    }

    /// <summary>What the schema says about the field in words, or null when that's nothing.</summary>
    internal static string? About(FormField field)
    {
        string unit = field.Schema.Unit is { } measured ? " " + measured : "";
        string? limits = (FieldLook.Number(field.Schema.Minimum), FieldLook.Number(field.Schema.Maximum)) switch
        {
            ({ } least, { } most) => $"From {least} to {most}{unit}.",
            ({ } least, null) => $"At least {least}{unit}.",
            (null, { } most) => $"At most {most}{unit}.",
            _ => null,
        };
        string? normal = field.Schema.Default is { ValueKind: not JsonValueKind.Null } value ? $"Default: {JsonValues.OneLine(value)}" : null;
        string about = string.Join('\n', new[] { field.Schema.Description, limits, normal }.OfType<string>());
        return about.Length > 0 ? about : null;
    }
}

/// <summary>
/// The button that takes a field's value out, or an item out of its list. When there's nothing to take it's only its
/// room, so the rows line up.
/// </summary>
internal sealed record ClearButton(FieldEdits Edits, FormField Field, bool CanClear) : UiView
{
    public const float Width = 16f;

    protected override UiView Build()
    {
        if (!CanClear)
        {
            return new VStack().Frame(width: Width);
        }

        bool isItem = Field.Part is { Key: null };
        var colors = Environment.Theme.Colors;
        return new Pressable(
            look => new Icon(IconName.Close)
                .FontSize(10f)
                .Foreground(look.Hovered ? colors.Foreground : colors.MutedForeground)
                .Frame(Width, FieldLook.Height),
            () => Edits.Reset(Field))
        {
            Focusable = false,
        }
        .Semantics(UiRole.Button, $"{(isItem ? "Remove" : "Reset")} {Field.Label}")
        .Tooltip(EditorLook.Tip(isItem ? "Remove from the list" : "Reset to the default", colors))
        .Id(FieldRow.ResetId(Field.Path));
    }
}

/// <summary>A value there's nothing to edit it with: its name, and the value as the file has it, on one line.</summary>
internal sealed record RawField(string Name, JsonElement Set, FormLook Look) : UiView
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
        new Text(Name).FontSize(12f).Foreground(Tone.Muted).LineLimit(1).Frame(width: Look.LabelWidth, alignment: Alignment.Leading),
        Value(Set),
    }
    .Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);
}
