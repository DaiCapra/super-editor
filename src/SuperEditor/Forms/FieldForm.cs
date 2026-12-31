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
        var fields = Schema.Names.Where(IsShown).Select(Shown).ToList();
        var groups = fields.Where(field => field.Applies).ToLookup(field => field.Field.Schema.Group, field => (field.Field, field.Row));
        UiView[] unused = [.. fields.Where(field => !field.Applies && field.IsSet).Select(field => field.Row)];
        return new VStack(HorizontalAlignment.Leading, 6f)
        {
            groups[null].Select(field => field.Row),
            groups.Where(group => group.Key is not null).Select(group => new FieldGroup(Edits, group.Key!, PathOf("/" + group.Key), [.. group])),
            Values.EnumerateObject().Select(member => member.Name).Distinct().Where(IsShown).Except(Schema.Names).Select(Unknown),
            unused.Length == 0 ? null : EditorLook.Note("Set, but not used now.").Id((Holder?.Path ?? Of?.Prefix) is { } inside ? "unused:" + inside : "unused"),
            unused,
        };
    }

    /// <summary>A field with its row, whether it applies, and whether the file has a value for it.</summary>
    private (FormField Field, UiView Row, bool Applies, bool IsSet) Shown(string name)
    {
        var field = FieldOf(name);

        // A dot goes between the names of a path, so a command can't reach a field with one in its own.
        bool canSet = field.Part is not null || !name.Contains('.');
        bool isSet = field.Set is not null || field.Mixed;

        // While what decides it differs between the things the form is of, there's no telling, so it applies.
        bool applies = Applies(field, Schema, Values) || Edits.Mixed(PathOf(field.Schema.ShowIf!.Field));
        var row = new FieldRow(Edits, field, Look, canSet && applies, CanClear: canSet && isSet && !field.Required).Id(FieldLook.RowId(field.Path));
        return (field, row, applies, isSet);
    }

    /// <summary>A field of an object that a command can name the fields of.</summary>
    /// <param name="values">What the file has in that object.</param>
    internal static FormField FieldOf(FormField holder, JsonElement values, string name)
    {
        var schema = holder.Schema.Field(name)!;
        return new FormField($"{holder.Path}.{name}", LabelOf(name, schema), schema, values.TryGetProperty(name, out var value) ? value : null, holder.Schema.Requires(name));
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
    private static string Spoken(string name) => string.Concat(name.Select((letter, i) =>
        i == 0 ? $"{char.ToUpperInvariant(letter)}"
        : char.IsUpper(letter) && !char.IsUpper(name[i - 1]) ? $" {char.ToLowerInvariant(letter)}"
        : $"{letter}"));

    private bool IsShown(string name) => Holder is not null || !NotFields.Contains(name);

    private string PathOf(string name) => Holder is null ? Of?.Prefix + name : $"{Holder.Path}.{name}";
}

/// <summary>
/// One field, one item of a list or one entry of a dictionary: its label or its key, what it's edited with and, when
/// there's a value it can do without, a button that takes that out. A default is quieter than a value the file has. Under
/// it is why the last edit came to nothing, or what a check found, with a button when a command fixes that.
/// </summary>
/// <param name="CanSet">Whether there's a way to change it at all.</param>
/// <param name="CanClear">Whether it has a value that can be taken out.</param>
public sealed record FieldRow(FieldEdits Edits, FormField Field, FormLook Look, bool CanSet, bool CanClear) : UiView
{
    /// <summary>How far what's inside a field is moved in from its label.</summary>
    private const float Indent = 10f;

    /// <summary>How see-through a control is while it shows a default.</summary>
    internal const float Quiet = 0.55f;

    /// <summary>The longest text that goes beside a control and not under it.</summary>
    private const int LongestBeside = 10;

    /// <summary>The id of what the running game has for a field.</summary>
    public static string InGameId(string path) => "now:" + path;

    /// <summary>The id of the button that puts a field back to its default, or takes an item out of its list.</summary>
    public static string ResetId(string path) => "reset:" + path;

    protected override UiView Build()
    {
        Use(() => Edits.EditorsStamp);

        // The parts of several values that differ can't be shown, and adding one would replace what each of them has.
        var editor = CanSet && Edits.Editors.For(Field.Schema) is { } known && (known.IsOneValue || !Field.Mixed) ? known : null;
        var field = new EditedField(Field, Edits, Look);
        var under = editor?.Under(field);

        // What's under a name is of something else, so that starts folded. The control stays as it is either way.
        bool startsFolded = editor is not null && Field.Schema.NamesSomething;

        // What an item is shows as its fields, and folding one would fold them all.
        bool canFold = under is not null && !Field.Schema.IsVector && (!Field.IsItem || startsFolded);
        bool folded = Use(() => startsFolded ? !Edits.Unfolded(Field) : Edits.Folded(Field.Path)) && canFold;

        // The record that the field names is made, changed and removed without the field changing.
        Use(() => startsFolded ? Edits.Subject.References : 0);

        // What's wrong in a part that's folded away, or that has no row of its own, is said here too.
        var (_, refused, fix) = Use(() => Edits.Problem(Field.Path, inside: folded || under is null));
        float opacity = Use(() => Edits.IsDefault(Field)) && editor is not null && (editor.IsOneValue || !Field.IsEmpty) ? Quiet : 1f;

        // The whole of what's folded away on one line says more than how many there are.
        var control = editor is null || (folded && !startsFolded)
            ? Field.Mixed ? FieldLook.Line(FieldLook.Differs) : FieldLook.Value(Field.Value)
            : editor.Beside(field).Opacity(opacity);

        // Only a thing's own fields have one, so it's no part of a table.
        var inGame = Use(() => Edits.InGame?.Invoke(Field));
        var now = inGame is null ? null : InGame(inGame).Id(InGameId(Field.Path));

        // It goes away while a slider is dragged, which mustn't make that wider under the mouse.
        bool beside = inGame?.Text.Length <= LongestBeside && !Field.Schema.IsVector && !NumberEditor.HasSlider(Field.Schema);
        var line = new HStack(VerticalAlignment.Center, 6f)
        {
            // An item with nothing under it has the whole line, as its place in the list says which it is.
            Field.IsItem && under is null ? null : Label(canFold, folded, startsFolded),
            control.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
            beside ? now?.LayoutPriority(1f) : null,
            new ClearButton(Edits, Field, CanClear),
        }
        .Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity);
        return new VStack(HorizontalAlignment.Leading, 4f)
        {
            editor is null ? line : FileDrop.On(Edits, Field, line),
            beside ? null : now?.Padding(0f, 0f, 0f, Look.LabelWidth + 6f),
            folded ? null : under?.Opacity(startsFolded ? 1f : opacity).Padding(0f, 0f, 0f, Indent),
            FieldLook.Fixable(
                FieldLook.Refused(refused ?? (Field.IsMissing ? "This has no default, so it has to be set." : null), Field.Path, Environment.Theme.Colors),
                "fix:" + Field.Path,
                fix,
                Edits),
        };
    }

    /// <summary>What the running game has, which a click has the file have too when it can.</summary>
    private UiView InGame(InGameValue value)
    {
        string text = $"now {value.Text}";
        var colors = Environment.Theme.Colors;
        return value.Json is null ? FieldLook.Line(text)
            : EditorLook.Clickable(look => FieldLook.Line(text).Foreground(look.Hovered ? colors.Foreground : colors.MutedForeground), () => Edits.Keep(Field))
                .Semantics(UiRole.Button, $"Keep {value.Text}")
                .Tooltip(EditorLook.Tip("Keep this in the scene", colors));
    }

    /// <summary>
    /// The field's name, which folds away what's under it when that can be. An item of a list has only the arrow to
    /// click, and so has an entry of a dictionary, after its key.
    /// </summary>
    private UiView Label(bool canFold, bool folded, bool startsFolded)
    {
        var colors = Environment.Theme.Colors;
        Action fold = startsFolded ? () => Edits.Unfold(Field) : () => Edits.Fold(Field.Path);
        if (Field.IsEntry)
        {
            return new HStack(VerticalAlignment.Center, 4f)
            {
                FieldLook.Explained(DictionaryEditor.Key(Field, Edits).Frame(width: Look.LabelWidth), Field, colors),
                canFold ? FoldButton.Alone(Field, folded, fold, colors) : null,
            };
        }

        var name = FieldLook.Line(Field.Label);
        if (!canFold)
        {
            return FieldLook.Explained(name.Frame(width: Look.LabelWidth, alignment: Alignment.Leading), Field, colors);
        }

        return Field.IsItem ? FoldButton.Alone(Field, folded, fold, colors) : FieldLook.Explained(
            new FoldButton(Field.Label, folded, fold, look => new HStack(VerticalAlignment.Center, 4f)
            {
                name,
                FoldButton.Arrow(folded, look, colors),
            }
            .Frame(width: Look.LabelWidth, height: FieldLook.Height, alignment: Alignment.Leading)).Id(FoldButton.IdOf(Field)),
            Field,
            colors);
    }
}

/// <summary>
/// The button that takes a field's value out, an item out of its list, or a key out of its dictionary. When there's
/// nothing to take it's only its room, so the rows line up.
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
        string tip = Field.IsItem ? "Remove from the list" : Field.IsEntry ? "Remove this key" : "Reset to the default";
        return EditorLook.IconButton(IconName.Close, 10f, Width, FieldLook.Height, $"{(Field.IsItem || Field.IsEntry ? "Remove" : "Reset")} {Field.Label}", colors, () => Edits.Reset(Field))
            .Tooltip(EditorLook.Tip(tip, colors))
            .Id(FieldRow.ResetId(Field.Path));
    }
}
