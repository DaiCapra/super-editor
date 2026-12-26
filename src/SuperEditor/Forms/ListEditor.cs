using System.Text.Json;
using Super.Ui;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>
/// A list of values: one row for each, which edits it as a field of that kind and can take it out, and a button that
/// adds one. Small objects are the rows of a table, as <see cref="ListTable"/> says. The list is sent whole, as commands name nothing by its position.
/// </summary>
internal static class ListEditor
{
    /// <summary>A curve or a spline is a list to the file, but as rows of numbers it would say nothing to anyone.</summary>
    /// <param name="all">Every editor there is, one of which has to edit what's in it.</param>
    public static bool Edits(FieldSchema schema, FieldEditors all) =>
        schema is { IsVector: false, Kind: null, Items: { } items } && all.For(items) is not null;

    public static UiView Beside(FormField field, FieldEdits edits, FormLook look) =>
        field.IsNull || field.Value is { ValueKind: JsonValueKind.Array } ? AddButton.For(field, edits, toList: true) : FieldLook.Value(field.Value);

    public static UiView? Under(FormField field, FieldEdits edits, FormLook look)
    {
        if (field.Count == 0)
        {
            return null;
        }

        bool inTable = ListTable.Fits(field, edits.Editors);
        return new VStack(HorizontalAlignment.Leading, 4f)
        {
            inTable ? new ListTableHeadings(field.Item(0), HasHandles: field.Count > 1) : null,
            Enumerable.Range(0, field.Count).Select(i => new ListItem(edits, field, look, i, inTable)),
        };
    }
}

/// <summary>
/// A button that adds a value. The value is the least its schema takes, or one from a list to pick from when it's the
/// name of something. A dictionary's needs a key as well, which is asked for first.
/// </summary>
/// <param name="Field">The field that gets the value, or the list or dictionary that gets one more.</param>
internal sealed record AddButton(FormField Field, FieldEdits Edits, bool ToList) : UiView
{
    /// <summary>The button, after a word that says so when there's nothing yet. A list that's full has none.</summary>
    public static UiView For(FormField field, FieldEdits edits, bool toList = false) => new HStack(VerticalAlignment.Center, 6f)
    {
        field.Count > 0 ? null : EditorLook.Note(field.IsNull ? FieldLook.None : "Empty"),
        toList && field.Count >= field.Schema.MaxItems ? null : new AddButton(field, edits, toList),
    };

    protected override UiView Build()
    {
        var picking = UseState(false);
        var entries = ToList ? Field.Schema.Entries : null;
        var schema = entries ?? (ToList ? Field.Schema.Items! : Field.Schema);
        Action<FormField, string> add = ToList ? Edits.Append : Edits.Set;
        string? start = FieldStart.Of(schema);
        if (start is null && !schema.NamesSomething)
        {
            return new Spacer();
        }

        Action press = start is null || entries is not null ? () => picking.Value = true : () => add(Field, start);
        var button = new Button("Add", press) { Style = ButtonStyle.Secondary };
        return FieldLook.Small(button.Id("add:" + Field.Path), Environment.Theme)
            .Popover(picking.Value, () => picking.Value = false, entries is null
                ? NamePicker.For(Edits, schema, picking, json => add(Field, json))
                : new EntryAdder(Field, Edits, start, picking));
    }
}
