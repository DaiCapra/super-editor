using System.Text.Json;
using Super.Ui;

namespace SuperEditor.Forms;

/// <summary>
/// A list of small objects as a table: a row for each, a column for each field, and the values edited in the cells.
/// What an object is made of has to be a few values that are each on one line, or it's a form of its own.
/// </summary>
internal static class ListTable
{
    /// <summary>How many columns the panel has room for.</summary>
    private const int MostColumns = 3;

    private const float ColumnGap = 6f;

    /// <summary>How wide a number or a toggle is beside one thing that needs more room, such as a name.</summary>
    private const float SmallColumn = 56f;

    /// <summary>The look of what's in a cell.</summary>
    public static FormLook Look { get; } = FormLook.Wide with { InCell = true };

    /// <summary>Whether a table shows all that a list has. A file can have something in it that no column is for.</summary>
    public static bool Fits(FormField list, FieldEditors editors) =>
        list.Schema.Items is { Names: { Count: > 0 and <= MostColumns } names } items
        && items.IsOnly("object")
        && names.All(name => editors.For(items.Field(name)!)?.IsOneValue == true)
        && list.Value is { ValueKind: JsonValueKind.Array } values
        && values.EnumerateArray().All(item => item.ValueKind == JsonValueKind.Object && item.EnumerateObject().All(member => names.Contains(member.Name)));

    /// <summary>A field's control in a cell, or its value alone when there's none for a cell, as after a project's own failed at it.</summary>
    /// <param name="look">The look of the cell, or null for <see cref="Look"/>.</param>
    public static UiView Control(FormField field, FieldEdits edits, FormLook? look = null) =>
        edits.Editors.For(field.Schema) is { IsOneValue: true } editor ? editor.Beside(new EditedField(field, edits, look ?? Look)) : FieldLook.Value(field.Value);

    /// <summary>
    /// A row's cells, one for each field of an item and each as wide as the others. When all but one are numbers and
    /// toggles, that one gets the room they don't need.
    /// </summary>
    public static UiView Line(FormField item, Func<FormField, UiView> cell)
    {
        var fields = item.Schema.Names.Select(item.Inside).ToList();
        UiView line = fields.Count(IsSmall) == fields.Count - 1
            ? new HStack(VerticalAlignment.Center, ColumnGap)
            {
                fields.Select(field => IsSmall(field)
                    ? cell(field).Frame(width: SmallColumn, alignment: Alignment.Leading)
                    : cell(field).Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)),
            }
            : new Grid(fields.Count, ColumnGap) { fields.Select(cell) };
        return line.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);

        static bool IsSmall(FormField field) => field.Schema.IsOnly("boolean", "integer", "number");
    }
}

/// <summary>The names of the columns of a <see cref="ListTable"/>, over the cells of the rows.</summary>
/// <param name="HasHandles">Whether the rows have handles to move them by, which take room before the first column.</param>
internal sealed record ListTableHeadings(FormField Item, bool HasHandles) : UiView
{
    protected override UiView Build() => new HStack(VerticalAlignment.Center, 6f)
    {
        ListTable.Line(Item, Heading),
        new VStack().Frame(width: ClearButton.Width),
    }
    .Frame(maxWidth: UiExtensions.Infinity)
    .Padding(0f, 0f, 0f, HasHandles ? ListItem.HandleWidth + ListItem.HandleGap : 0f);

    private static UiView Heading(FormField field)
    {
        string unit = field.Schema.Unit is { } measured ? $" ({measured})" : "";
        return FieldLook.Explained(FieldLook.Line(field.Label + unit), field, Environment.Theme.Colors);
    }
}

/// <summary>One object of a <see cref="ListTable"/>. Under it are the records that open where its cells name them, and what's wrong in it.</summary>
internal sealed record ListTableRow(FieldEdits Edits, FormField Item, bool CanClear) : UiView
{
    protected override UiView Build()
    {
        var fields = Item.Schema.Names.Select(Item.Inside).ToList();

        // The record that a cell names is changed and removed without the row changing.
        Use(() => fields.Count(Edits.Unfolded) is > 0 and var count ? (count, Edits.Subject.References) : default);
        var open = fields.Where(field => Edits.Unfolded(field) && Applies(field) && Edits.Referred(field) is not null).ToList();

        // What's wrong in a record that's open is said there.
        string? refused = Use(() => fields.Select(field => Edits.Refused(field.Path, inside: !open.Contains(field))).FirstOrDefault(problem => problem is not null));
        string? missing = fields.Find(field => field.IsMissing)?.Label;
        return new VStack(HorizontalAlignment.Leading, 4f)
        {
            new HStack(VerticalAlignment.Center, 6f)
            {
                ListTable.Line(Item, field => new TableCell(Edits, field, Applies(field))),
                new ClearButton(Edits, Item, CanClear),
            }
            .Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity),
            open.Select(field => new ReferredForm(Edits, field, Edits.Referred(field)!, FormLook.Wide)),
            FieldLook.Refused(refused ?? (missing is null ? null : $"{missing} has no default, so it has to be set."), Item.Path, Environment.Theme.Colors),
        };
    }

    private bool Applies(FormField field) => FieldForm.Applies(field, Item.Schema, Item.Value!.Value);
}

/// <summary>
/// One value of a row. A right click puts it back to its default. One that doesn't apply in this row is empty, unless
/// the file has a value for it, which then shows as it is. One that names a record has an arrow that opens it under the row.
/// </summary>
internal sealed record TableCell(FieldEdits Edits, FormField Field, bool Applies) : UiView
{
    protected override UiView Build()
    {
        Use(() => Edits.EditorsStamp);
        var colors = Environment.Theme.Colors;
        bool isDefault = Use(() => Edits.IsDefault(Field));
        bool unfolded = Use(() => Edits.Unfolded(Field));
        Use(() => Field.Schema.NamesSomething ? Edits.Subject.References : 0);
        var cell = !Applies
            ? Field.Set is null ? new Spacer() : FieldLook.Value(Field.Set).Tooltip(EditorLook.Tip("Set in the file, but it doesn't apply now", colors))
            : ListTable.Control(Field, Edits).Opacity(isDefault ? FieldRow.Quiet : 1f);
        if (Applies && Edits.Referred(Field) is not null)
        {
            cell = new HStack(VerticalAlignment.Center, 2f)
            {
                FoldButton.Alone(Field, !unfolded, () => Edits.Unfold(Field), colors),
                cell.Frame(maxWidth: UiExtensions.Infinity),
            };
        }

        cell = cell.Frame(maxWidth: UiExtensions.Infinity, minHeight: FieldLook.Height, alignment: Alignment.Leading);
        cell = Applies ? FileDrop.On(Edits, Field, cell) : cell;
        return (Field.Required || Field.Set is null ? cell : cell.ContextMenu([new MenuItem("Reset to the default", () => Edits.Reset(Field))]))
            .Id(FieldLook.RowId(Field.Path));
    }
}
