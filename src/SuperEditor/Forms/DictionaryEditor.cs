using System.Text.Json;
using Super.Ui;
using SuperEditor.Files;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>
/// A dictionary: one row for each key, with what's under it edited as a field of that kind. The key is typed in place of
/// a label, a button takes a row out, and another asks for a key and adds one. The dictionary is sent whole, as a key
/// can have a dot in it and no command could name that.
/// </summary>
internal static class DictionaryEditor
{
    /// <summary>What the path of a field for a key ends with, so it's not the one of the value under the key.</summary>
    internal const string KeyPath = ":key";

    /// <param name="all">Every editor there is, one of which has to edit what's in it.</param>
    public static bool Edits(FieldSchema schema, FieldEditors all) => schema is { Kind: null, Entries: { } entries } && all.For(entries) is not null;

    public static UiView Beside(FormField field, FieldEdits edits, FormLook look) =>
        field.IsNull || field.Value is { ValueKind: JsonValueKind.Object } ? AddButton.For(field, edits, toList: true) : FieldLook.Value(field.Value);

    public static UiView? Under(FormField field, FieldEdits edits, FormLook look) =>
        field.Value is not { ValueKind: JsonValueKind.Object } entries || field.Count == 0 ? null : new VStack(HorizontalAlignment.Leading, 4f)
        {
            entries.EnumerateObject().Select(entry => entry.Name).Distinct().Select(field.Inside)
                .Select(entry => new FieldRow(edits, entry, look, CanSet: true, CanClear: true).Id(FieldLook.RowId(entry.Path))),
        };

    /// <summary>The key of an entry, to call it something else. An edit of it is one of the whole dictionary.</summary>
    public static UiView Key(FormField entry, FieldEdits edits)
    {
        var part = entry.Part! with { IsKey = true };
        var key = new FormField(entry.Path + KeyPath, entry.Label, part.Holder.Schema, part.Holder.Set, Required: false, part) { Row = entry.Path };
        return new FieldText(key, edits, part.Key!, Renamed);
    }

    /// <summary>What's wrong with a key that's typed for an entry, or null when nothing is.</summary>
    public static string? Problem(FormField field, string key) => field.Value is { ValueKind: JsonValueKind.Object } entries && entries.TryGetProperty(key, out _)
        ? $"{key} is there already."
        : null;

    /// <summary>The whole dictionary with what's under a key under the typed one. An empty text is no key, so the old one stays.</summary>
    private static TypedValue Renamed(FormField field, string text)
    {
        string old = field.Part!.Key!;
        string key = text.Trim();
        return key.Length == 0 || key == old || field.Value is not { ValueKind: JsonValueKind.Object } entries ? default
            : Problem(field, key) is { } problem ? new TypedValue(null, problem)
            : new TypedValue(JsonValues.Object(entries.EnumerateObject().Select(entry => (entry.Name == old ? key : entry.Name, JsonValues.Spaced(entry.Value)))));
    }
}

/// <summary>
/// What the popup to add an entry to a dictionary holds: a box to type its key in. When only a person can say what goes
/// under it, as for the name of a model, that's asked for next.
/// </summary>
/// <param name="Start">What the value starts as, or null when it has to be picked.</param>
/// <param name="Open">Whether the popup shows, which adding the entry ends.</param>
internal sealed record EntryAdder(FormField Field, FieldEdits Edits, string? Start, State<bool> Open) : UiView
{
    private const float Width = 200f;

    protected override UiView Build()
    {
        var typed = UseState("");
        var entered = UseState(false);
        string key = typed.Value.Trim();
        if (entered.Value)
        {
            return NamePicker.For(Edits, Field.Schema.Entries!, Open, json => Edits.Append(Field, key, json));
        }

        string path = Field.Path + DictionaryEditor.KeyPath;
        string? problem = DictionaryEditor.Problem(Field, key);
        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            FieldLook.Small(
                new TextField("Key, then Enter", typed.Value, text => typed.Value = text) { OnSubmit = _ => Enter() }.Id(FieldLook.Id(path)).DefaultFocus(),
                Environment.Theme),
            FieldLook.Refused(problem, path, Environment.Theme.Colors),
        }
        .Frame(width: Width, alignment: Alignment.TopLeading);

        void Enter()
        {
            if (key.Length == 0 || problem is not null)
            {
                return;
            }

            if (Start is null)
            {
                entered.Value = true;
                return;
            }

            Open.Value = false;
            Edits.Append(Field, key, Start);
        }
    }
}
