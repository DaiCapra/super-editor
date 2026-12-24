using System.Text;
using System.Text.Json;
using Super.Ui;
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

    protected override UiView Build()
    {
        var form = new VStack(HorizontalAlignment.Leading, 6f);
        var grouped = new List<(FormField Field, UiView Row)>();
        var unused = new List<UiView>();
        foreach (string name in Schema.Names.Where(IsShown))
        {
            var field = FieldOf(name);

            // A dot goes between the names of a path, so a command can't reach a field with one in its own.
            bool canSet = field.Part is not null || !name.Contains('.');
            bool isSet = field.Set is not null || field.Mixed;

            // While what decides it differs between the things the form is of, there's no telling, so it applies.
            bool applies = Applies(field, Schema, Values) || Edits.Mixed(PathOf(field.Schema.ShowIf!.Field));
            var row = new FieldRow(Edits, field, Look, canSet && applies, CanClear: canSet && isSet && !field.Required).Id(FieldLook.RowId(field.Path));
            if (applies && field.Schema.Group is null)
            {
                form.Add(row);
            }
            else if (applies)
            {
                grouped.Add((field, row));
            }
            else if (isSet)
            {
                unused.Add(row);
            }
        }

        form.Add(grouped.GroupBy(field => field.Field.Schema.Group!).Select(group => new FieldGroup(Edits, group.Key, PathOf("/" + group.Key), [.. group])));
        form.Add(Values.EnumerateObject().Select(member => member.Name).Distinct().Where(IsShown).Except(Schema.Names).Select(Unknown));
        if (unused.Count > 0)
        {
            form.Add(EditorLook.Note("Set in the file, but these don't apply now.").Id((Holder?.Path ?? Of?.Prefix) is { } inside ? "unused:" + inside : "unused"));
            form.Add(unused);
        }

        return form;
    }

    private FormField FieldOf(string name)
    {
        // No command names a field inside an item of a list, so that's a part as the item is.
        if (Holder is { Part: not null })
        {
            return Holder.Inside(name);
        }

        string path = PathOf(name);
        var schema = Schema.Field(name)!;
        JsonElement? set = Values.TryGetProperty(name, out var value) ? value : null;
        return new FormField(path, LabelOf(name, schema), schema, set, Schema.Requires(name)) { Mixed = Edits.Mixed(path), Of = Holder?.Target ?? Of };
    }

    /// <summary>A value the schema has no field for: its name, and the value as the file has it, on one line.</summary>
    private UiView Unknown(string name) => new HStack(VerticalAlignment.Center, 6f)
    {
        FieldLook.Line(name).Frame(width: Look.LabelWidth, alignment: Alignment.Leading),
        FieldLook.Value(Values.GetProperty(name)),
    }
    .Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
    .Id(FieldLook.RowId(PathOf(name)));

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

    /// <summary>What a person reads for a field.</summary>
    internal static string LabelOf(string name, FieldSchema schema) => schema.Title ?? Spoken(name);

    /// <summary>A field's name as a person would write it, such as <c>Upgrades to</c> for <c>upgradesTo</c>.</summary>
    private static string Spoken(string name)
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
    /// <summary>How far what's inside a field is moved in from its label.</summary>
    private const float Indent = 10f;

    /// <summary>How see-through a control is while it shows a default.</summary>
    internal const float Quiet = 0.55f;

    /// <summary>The id of the button that puts a field back to its default, or takes an item out of its list.</summary>
    public static string ResetId(string path) => "reset:" + path;

    protected override UiView Build()
    {
        var editor = CanSet ? FieldEditors.For(Field.Schema) : null;
        if (Field.Mixed && editor?.IsOneValue != true)
        {
            // Its parts can't be shown, and adding one would replace what each of them has.
            editor = null;
        }

        bool startsFolded = editor?.StartsFolded == true;
        var under = editor?.Under(Field, Edits, Look);

        // What an item is shows as its fields, and folding one would fold them all.
        bool canFold = under is not null && editor!.Folds && (!Field.IsItem || startsFolded);
        bool folded = Use(() => startsFolded ? !Edits.Unfolded(Field) : Edits.Folded(Field.Path)) && canFold;

        // The record that the field names is made, changed and removed without the field changing.
        Use(() => startsFolded ? Edits.Subject.References : 0);

        // What's wrong in a part that's folded away is said here too.
        string? refused = Use(() => folded ? Edits.RefusedIn(Field.Path) : Edits.Refused(Field.Path));
        float opacity = Use(() => Edits.IsDefault(Field)) && editor?.ShowsValue(Field) == true ? Quiet : 1f;

        // The whole of what's folded away on one line says more than how many there are.
        var control = editor is null || (folded && !startsFolded)
            ? Field.Mixed ? FieldLook.Line(FieldLook.Differs) : FieldLook.Value(Field.Value)
            : editor.Of(Field, Edits, Look).Opacity(opacity);
        return new VStack(HorizontalAlignment.Leading, 4f)
        {
            new HStack(VerticalAlignment.Center, 6f)
            {
                // An item with nothing under it has the whole line, as its place in the list says which it is.
                Field.IsItem && under is null ? null : Label(canFold, folded, startsFolded),
                control.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
                new ClearButton(Edits, Field, CanClear),
            }
            .Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity),
            folded ? null : under?.Opacity(startsFolded ? 1f : opacity).Padding(0f, 0f, 0f, Indent),
            FieldLook.Refused(refused ?? (Field.IsMissing ? "This has no default, so it has to be set." : null), Field.Path, Environment.Theme.Colors),
        };
    }

    /// <summary>The field's name, which folds away what's under it when that can be. An item of a list has only the arrow to click.</summary>
    private UiView Label(bool canFold, bool folded, bool startsFolded)
    {
        var colors = Environment.Theme.Colors;
        var name = FieldLook.Line(Field.Label);
        if (!canFold)
        {
            return FieldLook.Explained(name.Frame(width: Look.LabelWidth, alignment: Alignment.Leading), Field, colors);
        }

        Action fold = startsFolded ? () => Edits.Unfold(Field) : () => Edits.Fold(Field.Path);
        var button = new FoldButton(Field.Label, folded, fold, look => Field.IsItem ? FoldButton.Arrow(folded, look, colors) : new HStack(VerticalAlignment.Center, 4f)
        {
            name,
            FoldButton.Arrow(folded, look, colors),
        }
        .Frame(width: Look.LabelWidth, height: FieldLook.Height, alignment: Alignment.Leading)).Id("fold:" + Field.Path);
        return Field.IsItem ? button : FieldLook.Explained(button, Field, colors);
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

        var colors = Environment.Theme.Colors;
        return EditorLook.IconButton(IconName.Close, 10f, Width, FieldLook.Height, $"{(Field.IsItem ? "Remove" : "Reset")} {Field.Label}", colors, () => Edits.Reset(Field))
            .Tooltip(EditorLook.Tip(Field.IsItem ? "Remove from the list" : "Reset to the default", colors))
            .Id(FieldRow.ResetId(Field.Path));
    }
}
