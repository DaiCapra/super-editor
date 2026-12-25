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

    /// <summary>The look of what's in a cell.</summary>
    public static FormLook Look { get; } = FormLook.Wide with { InCell = true };

    /// <summary>Whether a table shows all that a list has. A file can have something in it that no column is for.</summary>
    public static bool Fits(FormField list) =>
        list.Schema.Items is { Names: { Count: > 0 and <= MostColumns } names } items
        && items.IsOnly("object")
        && names.All(name => FieldEditors.For(items.Field(name)!)?.IsOneValue == true)
        && list.Value is { ValueKind: JsonValueKind.Array } values
        && values.EnumerateArray().All(item => item.ValueKind == JsonValueKind.Object && item.EnumerateObject().All(member => names.Contains(member.Name)));

    /// <summary>A row's cells, one for each field of an item and each as wide as the others.</summary>
    public static UiView Line(FormField item, Func<FormField, UiView> cell) => new Grid(item.Schema.Names.Count, ColumnGap)
    {
        item.Schema.Names.Select(name => cell(item.Inside(name))),
    }
    .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);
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

/// <summary>One object of a <see cref="ListTable"/>, and under it what's wrong in it.</summary>
internal sealed record ListTableRow(FieldEdits Edits, FormField Item, bool CanClear) : UiView
{
    protected override UiView Build()
    {
        string? refused = Use(() => Edits.Refused(Item.Path, inside: true));
        string? missing = Item.Schema.Names.Select(Item.Inside).FirstOrDefault(field => field.IsMissing)?.Label;
        return new VStack(HorizontalAlignment.Leading, 4f)
        {
            new HStack(VerticalAlignment.Center, 6f)
            {
                ListTable.Line(Item, field => new TableCell(Edits, field, FieldForm.Applies(field, Item.Schema, Item.Value!.Value))),
                new ClearButton(Edits, Item, CanClear),
            }
            .Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity),
            FieldLook.Refused(refused ?? (missing is null ? null : $"{missing} has no default, so it has to be set."), Item.Path, Environment.Theme.Colors),
        };
    }
}

/// <summary>
/// One value of a row. A right click puts it back to its default. One that doesn't apply in this row is empty, unless
/// the file has a value for it, which then shows as it is.
/// </summary>
internal sealed record TableCell(FieldEdits Edits, FormField Field, bool Applies) : UiView
{
    protected override UiView Build()
    {
        bool isDefault = Use(() => Edits.IsDefault(Field));
        var cell = !Applies
            ? Field.Set is null ? new Spacer() : FieldLook.Value(Field.Set).Tooltip(EditorLook.Tip("Set in the file, but it doesn't apply now", Environment.Theme.Colors))
            : FieldEditors.For(Field.Schema)!.Of(Field, Edits, ListTable.Look).Opacity(isDefault ? FieldRow.Quiet : 1f);
        cell = cell.Frame(maxWidth: UiExtensions.Infinity, minHeight: FieldLook.Height, alignment: Alignment.Leading);
        return (Field.Required || Field.Set is null ? cell : cell.ContextMenu([new MenuItem("Reset to the default", () => Edits.Reset(Field))]))
            .Id(FieldLook.RowId(Field.Path));
    }
}
