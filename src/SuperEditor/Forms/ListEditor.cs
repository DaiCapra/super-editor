using System.Text.Json;
using Super.Ui;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>
/// A list of values: one row for each, which edits it as a field of that kind and can take it out, and a button that
/// adds one. Small objects are the rows of a table, as <see cref="ListTable"/> says. The list is sent whole, as commands name nothing by its position.
/// </summary>
internal sealed class ListEditor : IFieldEditor
{
    /// <summary>A curve or a spline is a list to the file, but as rows of numbers it would say nothing to anyone.</summary>
    public bool Edits(FieldSchema schema) =>
        schema is { IsVector: false, Kind: null, Items: { } items } && FieldEditors.For(items) is not null;

    public UiView Of(FormField field, FieldEdits edits, FormLook look)
    {
        if (!field.IsNull && field.Value is not { ValueKind: JsonValueKind.Array })
        {
            return FieldLook.Value(field.Value);
        }

        return new HStack(VerticalAlignment.Center, 6f)
        {
            field.Count > 0 ? null : EditorLook.Note(field.IsNull ? FieldLook.None : "Empty"),
            field.Count >= field.Schema.MaxItems ? null : new AddButton(field, edits, ToList: true),
        };
    }

    public UiView? Under(FormField field, FieldEdits edits, FormLook look)
    {
        if (field.Count == 0)
        {
            return null;
        }

        bool inTable = ListTable.Fits(field);
        return new VStack(HorizontalAlignment.Leading, 4f)
        {
            inTable ? new ListTableHeadings(field.Item(0), HasHandles: field.Count > 1) : null,
            Enumerable.Range(0, field.Count).Select(i => new ListItem(edits, field, look, i, inTable)),
        };
    }

    public bool IsOneValue => false;

    public bool ShowsValue(FormField field) => field.Count > 0;
}

/// <summary>An object with fields of its own, which are a form inside the form. One that isn't there can be added.</summary>
internal sealed class ObjectEditor : IFieldEditor
{
    public bool Edits(FieldSchema schema) => schema.IsOnly("object") && schema.Names.Count > 0;

    public UiView Of(FormField field, FieldEdits edits, FormLook look) =>
        field.IsNull ? AddButton.For(field, edits)
        : field.Value is { ValueKind: JsonValueKind.Object } ? new Spacer()
        : FieldLook.Value(field.Value);

    public UiView? Under(FormField field, FieldEdits edits, FormLook look) =>
        field.Value is { ValueKind: JsonValueKind.Object } values ? new FieldForm(edits, field.Schema, values, look, field) : null;

    public bool IsOneValue => false;
}

/// <summary>
/// A button that adds a value. The value is the least its schema takes, or one from a list to pick from when it's the
/// name of something.
/// </summary>
/// <param name="Field">The field that gets the value, or the list that gets an item.</param>
internal sealed record AddButton(FormField Field, FieldEdits Edits, bool ToList = false) : UiView
{
    /// <summary>What a field that's null shows: that it is, and the button.</summary>
    public static UiView For(FormField field, FieldEdits edits) => new HStack(VerticalAlignment.Center, 6f)
    {
        EditorLook.Note(FieldLook.None),
        new AddButton(field, edits),
    };

    protected override UiView Build()
    {
        var picking = UseState(false);
        var schema = ToList ? Field.Schema.Items! : Field.Schema;
        Action<FormField, string> add = ToList ? Edits.Append : Edits.Set;
        string? start = FieldStart.Of(schema);
        if (start is null && !schema.NamesSomething)
        {
            return new Spacer();
        }

        Action press = start is null ? () => picking.Value = true : () => add(Field, start);
        var button = new Button("Add", press) { Style = ButtonStyle.Secondary };
        return FieldLook.Small(button.Id("add:" + Field.Path), Environment.Theme)
            .Popover(picking.Value, () => picking.Value = false, new NamePicker(Edits, schema, picking, json => add(Field, json)));
    }
}
