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
            return RawField.Value(field.Value);
        }

        int count = Count(field);
        return new HStack(VerticalAlignment.Center, 6f)
        {
            count > 0 ? null : new Text(field.IsNull ? FieldLook.None : "Empty").FontSize(12f).Foreground(Tone.Muted),
            count >= field.Schema.MaxItems ? null : new AddButton(field, field.Schema.Items!, edits, json => edits.Append(field, json)),
        };
    }

    public UiView? Under(FormField field, FieldEdits edits, FormLook look)
    {
        int count = Count(field);
        if (count == 0)
        {
            return null;
        }

        bool inTable = ListTable.Fits(field);
        var rows = new VStack(HorizontalAlignment.Leading, 4f) { inTable ? ListTable.Headings(field.Item(0), hasHandles: count > 1) : null };
        for (int i = 0; i < count; i++)
        {
            rows.Add(new ListItem(edits, field, field.Item(i), look, i, count, inTable));
        }

        return rows;
    }

    public bool Folds => true;

    public bool ShowsValue(FormField field) => Count(field) > 0;

    private static int Count(FormField field) => field.Value is { ValueKind: JsonValueKind.Array } list ? list.GetArrayLength() : 0;
}

/// <summary>An object with fields of its own, which are a form inside the form. One that isn't there can be added.</summary>
internal sealed class ObjectEditor : IFieldEditor
{
    public bool Edits(FieldSchema schema) => schema.IsOnly("object") && schema.Names.Count > 0;

    public UiView Of(FormField field, FieldEdits edits, FormLook look) =>
        field.IsNull ? AddButton.For(field, edits)
        : field.Value is { ValueKind: JsonValueKind.Object } ? new Spacer()
        : RawField.Value(field.Value);

    public UiView? Under(FormField field, FieldEdits edits, FormLook look) =>
        field.Value is { ValueKind: JsonValueKind.Object } values ? new FieldForm(edits, field.Schema, values, look, field) : null;

    public bool Folds => true;

    public bool ShowsValue(FormField field) => !field.IsNull;
}

/// <summary>
/// A button that adds a value. The value is the least its schema takes, or one from a list to pick from when it's the
/// name of something.
/// </summary>
/// <param name="Field">The field that gets the value, or the list that gets an item.</param>
/// <param name="Schema">What's added.</param>
internal sealed record AddButton(FormField Field, FieldSchema Schema, FieldEdits Edits, Action<string> OnAdd) : UiView
{
    /// <summary>The id of the button for a field.</summary>
    public static string IdOf(string path) => "add:" + path;

    /// <summary>What a field that's null shows: that it is, and the button.</summary>
    public static UiView For(FormField field, FieldEdits edits) => new HStack(VerticalAlignment.Center, 6f)
    {
        new Text(FieldLook.None).FontSize(12f).Foreground(Tone.Muted),
        new AddButton(field, field.Schema, edits, json => edits.Set(field, json)),
    };

    protected override UiView Build()
    {
        var picking = UseState(false);
        string? start = FieldStart.Of(Schema);
        if (start is null && !Schema.NamesSomething)
        {
            return new Spacer();
        }

        var button = new Button("Add", () =>
        {
            if (start is null)
            {
                picking.Value = true;
            }
            else
            {
                OnAdd(start);
            }
        })
        {
            Style = ButtonStyle.Secondary,
        };
        return FieldLook.Small(button.Id(IdOf(Field.Path)), Environment.Theme)
            .Popover(picking.Value, () => picking.Value = false, new NamePicker(Edits, Schema, json =>
            {
                picking.Value = false;
                OnAdd(json);
            }));
    }

    /// <summary>The action is made anew each time, and does the same for the same field.</summary>
    public bool Equals(AddButton? other) => other is not null && Field == other.Field && ReferenceEquals(Schema, other.Schema) && ReferenceEquals(Edits, other.Edits);

    public override int GetHashCode() => Field.GetHashCode();
}
