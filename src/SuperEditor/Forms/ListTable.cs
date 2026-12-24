using System.Text.Json;
using Super.Ui;
using SuperEditor.Records;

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
        && names.All(name => items.Field(name) is { } field && IsSmall(field))
        && list.Value is { ValueKind: JsonValueKind.Array } values
        && values.EnumerateArray().All(item => item.ValueKind == JsonValueKind.Object && item.EnumerateObject().All(member => names.Contains(member.Name)));

    /// <summary>The names of the columns, over the cells of the rows.</summary>
    /// <param name="hasHandles">Whether the rows have handles to move them by, which take room before the first column.</param>
    public static UiView Headings(FormField item, bool hasHandles) => new TableHeadings(item, hasHandles);

    /// <summary>A row's cells, each as wide as the others.</summary>
    public static UiView Line(IEnumerable<UiView> cells, int count)
    {
        var line = new Grid(count, ColumnGap);
        foreach (var cell in cells)
        {
            line.Add(cell);
        }

        return line.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);
    }

    private static bool IsSmall(FieldSchema field) => FieldEditors.For(field) is ChoiceEditor or ToggleEditor or NumberEditor or NameEditor or TextEditor;

    private sealed record TableHeadings(FormField Item, bool HasHandles) : UiView
    {
        private const float TipWidth = 260f;

        protected override UiView Build()
        {
            var names = Item.Schema.Names;
            return new HStack(VerticalAlignment.Center, 6f)
            {
                Line(names.Select(name => Heading(Item.Inside(name))), names.Count),
                new VStack().Frame(width: ClearButton.Width),
            }
            .Frame(maxWidth: UiExtensions.Infinity)
            .Padding(0f, 0f, 0f, HasHandles ? ListItem.HandleWidth + ListItem.HandleGap : 0f);
        }

        private UiView Heading(FormField field)
        {
            string unit = field.Schema.Unit is { } measured ? $" ({measured})" : "";
            var name = new Text(field.Label + unit).FontSize(12f).Foreground(Tone.Muted).LineLimit(1);
            return FieldRow.About(field) is { } about ? name.Tooltip(EditorLook.Tip(about, Environment.Theme.Colors, TipWidth)) : name;
        }
    }
}

/// <summary>One object of a <see cref="ListTable"/>, and under it what's wrong in it.</summary>
internal sealed record ListTableRow(FieldEdits Edits, FormField Item, bool CanClear) : UiView
{
    protected override UiView Build()
    {
        string? refused = Use(() => Edits.RefusedIn([Item.Path]));
        FormField[] fields = [.. Item.Schema.Names.Select(Item.Inside)];
        var row = new VStack(HorizontalAlignment.Leading, 4f)
        {
            new HStack(VerticalAlignment.Center, 6f)
            {
                ListTable.Line(fields.Select(field => new TableCell(Edits, field, FieldForm.Applies(field, Item.Schema, Item.Value!.Value))), fields.Length),
                new ClearButton(Edits, Item, CanClear),
            }
            .Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity),
        };
        string? missing = fields.FirstOrDefault(field => field.Required && field.Set is null)?.Label;
        if ((refused ?? (missing is null ? null : $"{missing} has no default, so it has to be set.")) is { } problem)
        {
            row.Add(new Text(problem).FontSize(12f).Foreground(Environment.Theme.Colors.Destructive).Id("refused:" + Item.Path));
        }

        return row;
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
        bool typed = Use(() => Edits.Typed(Field.Path) is not null);
        var cell = !Applies
            ? Field.Set is null ? new Spacer() : RawField.Value(Field.Set).Tooltip(EditorLook.Tip("Set in the file, but it doesn't apply now", Environment.Theme.Colors))
            : FieldEditors.For(Field.Schema)!.Of(Field, Edits, ListTable.Look).Opacity(Field.Set is null && !typed ? FieldRow.Quiet : 1f);
        cell = cell.Frame(maxWidth: UiExtensions.Infinity, minHeight: FieldLook.Height, alignment: Alignment.Leading);
        return (Field.Required || Field.Set is null ? cell : cell.ContextMenu([new MenuItem("Reset to the default", () => Edits.Reset(Field))]))
            .Id(FieldLook.RowId(Field.Path));
    }
}
