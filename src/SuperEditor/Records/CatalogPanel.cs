using Super.Ui;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;

namespace SuperEditor.Records;

/// <summary>
/// A catalog as a table, in the middle of the window where the scene view is while the scene shows. A click on a row
/// selects its record for the form beside it, and one on a column's title sorts by it. The cells of the selected record
/// are fields to type in, where a value fits on a line.
/// </summary>
internal sealed record CatalogPanel(RecordSession Records, CatalogTable Table, RecordNames Names, RecordClicks Clicks) : UiView
{
    private const float FilterWidth = 260f;

    protected override UiView Build()
    {
        string? catalog = Use(() => Records.Catalog);
        string filter = Use(() => Table.Filter);
        var rows = Use(() => Table.Rows);
        var columns = Use(() => Table.Columns);
        int all = Use(() => Records.InCatalog.Count);
        bool naming = Use(() => Names.Renaming is not null);
        string? refused = Use(() => Table.Refused);
        var theme = Environment.Theme;
        UiView content = catalog is null ? EditorLook.Note("There's no catalog to show.", 13f).Padding(CatalogRows.Inset) : new VStack(HorizontalAlignment.Leading, 0f)
        {
            // The filter gives the keyboard to an id that's to be typed in the list, as another one.
            new HStack(VerticalAlignment.Center, 10f)
            {
                new Text(catalog).FontSize(13f).Weight(FontWeight.SemiBold).LineLimit(1),
                EditorLook.Note(rows.Count == all ? $"{all}" : $"{rows.Count} of {all}").Id("catalog-count"),
                new Spacer(),
                new Menu("Columns", [.. Table.Choices.Select(column => new MenuItem(column.Title, () => Table.Toggle(column)) { Checked = columns.Contains(column) })])
                    .ControlSize(ControlSize.Small)
                    .Id("catalog-columns"),
                FieldLook.Small(new TextField("Filter, such as axe or weight>2", filter, typed => Table.Filter = typed).Id("catalog-filter"), theme).Frame(width: FilterWidth),
            }
            .AsHeader()
            .Background(theme.Colors.Surface)
            .Id(naming),
            new Divider(),
            Records.CatalogProblem is { } problem
                ? new Text(problem).FontSize(12f).Foreground(theme.Colors.Warning).Padding(CatalogRows.Inset).Id("catalog-problem")
                : new CatalogRows(Records, Table, Clicks, columns, rows).Id(catalog),
            FieldLook.Refused(refused, "catalog", theme.Colors)?.Padding(CatalogRows.Inset, 6f),
        };
        return content.Stretched().Background(theme.Colors.Background).Id("catalog");
    }
}

/// <summary>The titles and the rows. They scroll sideways together, and the rows up and down under the titles.</summary>
internal sealed record CatalogRows(RecordSession Records, CatalogTable Table, RecordClicks Clicks, IReadOnlyList<CatalogColumn> Columns, IReadOnlyList<ListedRecord> Rows) : UiView
{
    public const float Inset = 12f;
    public const float Gap = 14f;

    /// <summary>The room at the right end that the scroll bar can have.</summary>
    private const float Lane = 14f;

    public static float WidthOf(CatalogColumn column) => column.Schema switch
    {
        _ when column.IsNumber => 92f,
        { } schema when schema.IsOnly("boolean") || schema.Choices.Count > 0 => 84f,
        { IsVector: true } => 110f,
        _ => 130f,
    };

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        string? sorted = Use(() => Table.Sorted);
        bool descending = Use(() => Table.Descending);
        var byFile = Rows.ToDictionary(row => row.Record.File);
        float width = Columns.Sum(column => WidthOf(column) + Gap) + Inset * 2f + Lane;
        var titles = new HStack(VerticalAlignment.Center, Gap) { Columns.Select(column => Title(column, column.Path == sorted ? descending : null, colors)) };
        var table = new VStack(HorizontalAlignment.Leading, 0f)
        {
            titles.Padding(Inset, 0f).Frame(height: HierarchyPanel.RowHeight + 4f, minWidth: width, alignment: Alignment.Leading),
            new Rectangle().Fill(colors.Border).Frame(width: width, height: 1f),
            Rows.Count == 0
                ? EditorLook.Note(Records.InCatalog.Count == 0 ? "This catalog has no records yet." : "Nothing fits the filter.").Padding(Inset).Id("catalog-empty")

                // A row goes by its file, so it stays the same one after an edit and the keyboard stays in its cells.
                : new ScrollView { new LazyVStack<string>(Table.Files, file => new CatalogRow(Records, Table, Clicks, Columns, byFile[file]), HierarchyPanel.RowHeight) }
                    .Frame(width: width, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading),
        };
        return new ScrollView(Axis.Horizontal) { table.Frame(width: width, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading) }
            .Stretched();
    }

    private UiView Title(CatalogColumn column, bool? down, ThemeColors colors) => EditorLook.Clickable(
        look =>
        {
            var title = new Text(column.Title).FontSize(12f).Weight(FontWeight.Medium).LineLimit(1)
                .Foreground(down is not null || look.Hovered ? colors.Foreground : colors.MutedForeground);
            UiView face = down is { } descending
                ? new HStack(VerticalAlignment.Center, 3f) { title, new Icon(descending ? IconName.ChevronDown : IconName.ChevronUp).FontSize(11f).Foreground(colors.Foreground) }
                : title;
            return face.Frame(WidthOf(column), HierarchyPanel.RowHeight, alignment: column.IsNumber ? Alignment.Trailing : Alignment.Leading);
        },
        () => Table.SortBy(column.Path))
    .Semantics(UiRole.Button, column.Title, down switch { true => "Descending", false => "Ascending", null => null })
    .Id("sort:" + column.Path);
}

/// <summary>
/// One record of the table. A default is quieter than a value the record's file has. While it's the only one that's
/// selected, its cells are edited where they are, each with what the form has for that field.
/// </summary>
internal sealed record CatalogRow(RecordSession Records, CatalogTable Table, RecordClicks Clicks, IReadOnlyList<CatalogColumn> Columns, ListedRecord Listed) : UiView
{
    /// <summary>How much of a value is laid out. No more than this fits in a cell.</summary>
    private const int LongestValue = 60;

    protected override UiView Build()
    {
        string file = Listed.Record.File;
        bool picked = Use(() => Records.Picked.Contains(file));
        bool alone = Use(() => Records.Picked.Count == 1) && picked;
        Use(() => Table.Edits.EditorsStamp);
        var colors = Environment.Theme.Colors;
        var cells = new HStack(VerticalAlignment.Center, CatalogRows.Gap) { Columns.Select(column => Cell(column, picked, alone, colors)) }.Padding(CatalogRows.Inset, 0f);
        return EditorLook.Clickable(
            look => cells.AsRow(HierarchyPanel.RowHeight, picked, look.Hovered, colors),
            () => Clicks.Click(Listed.Record, Table.Files))
        .Semantics(UiRole.Option, Listed.Record.Id, isChecked: picked)
        .ContextMenu(Clicks.Menu(Listed))
        .Id("row:" + file);
    }

    private UiView Cell(CatalogColumn column, bool picked, bool alone, ThemeColors colors)
    {
        if (alone && column.Field(Listed, Table.Edits.Editors) is { } field)
        {
            return new CatalogCell(Table.Edits, field).Frame(width: CatalogRows.WidthOf(column), alignment: Alignment.Leading);
        }

        bool isId = column.Schema is null;
        var (value, isDefault) = column.Of(Listed);
        string text = isId ? Listed.Record.Id : CatalogColumn.Text(value);
        var ink = isDefault ? colors.MutedForeground with { A = colors.MutedForeground.A * 0.7f }
            : isId && !Listed.Readable ? colors.Warning
            : EditorLook.RowInk(picked, colors);
        return new Text(text.Length > LongestValue ? text[..LongestValue] : text)
            .FontSize(12f)
            .Foreground(ink)
            .LineLimit(1)
            .Frame(width: CatalogRows.WidthOf(column), alignment: column.IsNumber ? Alignment.Trailing : Alignment.Leading);
    }
}

/// <summary>A value of the selected record, in the field it's edited with.</summary>
internal sealed record CatalogCell(FieldEdits Edits, FormField Field) : UiView
{
    protected override UiView Build()
    {
        Use(() => Edits.EditorsStamp);
        bool isDefault = Use(() => Edits.IsDefault(Field));
        return ListTable.Control(Field, Edits, ListTable.Look with { Waits = true }).Opacity(isDefault ? FieldRow.Quiet : 1f);
    }
}
