using Super.Ui;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;

namespace SuperEditor.Records;

/// <summary>
/// A catalog as a table, in the middle of the window where the scene view is while the scene shows. A click on a row
/// selects its record for the form beside it, and one on a column's title sorts by it.
/// </summary>
internal sealed record CatalogPanel(RecordSession Records, CatalogTable Table, RecordNames Names, RecordClicks Clicks) : UiView
{
    public const string PanelId = "catalog";
    public const string FilterId = "catalog-filter";
    public const string CountId = "catalog-count";

    private const float FilterWidth = 260f;
    private const float Inset = 12f;

    /// <summary>The id of a column's title.</summary>
    public static string TitleId(string path) => "sort:" + path;

    /// <summary>The id of a record's row.</summary>
    public static string RowId(string file) => "row:" + file;

    protected override UiView Build()
    {
        string? catalog = Use(() => Records.Catalog);
        string filter = Use(() => Table.Filter);
        var rows = Use(() => Table.Rows);
        var columns = Use(() => Table.Columns);
        int all = Use(() => Records.InCatalog.Count);
        bool naming = Use(() => Names.Renaming is not null);
        var theme = Environment.Theme;
        var panel = new VStack(HorizontalAlignment.Leading, 0f);
        if (catalog is null)
        {
            panel.Add(EditorLook.Note("There's no catalog to show.", 13f).Padding(Inset));
        }
        else
        {
            // The filter gives the keyboard to an id that's to be typed in the list, as another one.
            panel.Add(new HStack(VerticalAlignment.Center, 10f)
            {
                new Text(catalog).FontSize(13f).Weight(FontWeight.SemiBold).LineLimit(1),
                EditorLook.Note(rows.Count == all ? $"{all}" : $"{rows.Count} of {all}").Id(CountId),
                new Spacer(),
                FieldLook.Small(new TextField("Filter, such as axe or weight>2", filter, typed => Table.Filter = typed).Id(FilterId), theme).Frame(width: FilterWidth),
            }
            .AsHeader()
            .Background(theme.Colors.Surface)
            .Id(naming));
            panel.Add(new Divider());
            panel.Add(Records.CatalogProblem is { } problem
                ? new Text(problem).FontSize(12f).Foreground(theme.Colors.Warning).Padding(Inset).Id("catalog-problem")
                : new CatalogRows(Records, Table, Clicks, columns, rows).Id(catalog));
        }

        return panel
            .Stretched()
            .Background(theme.Colors.Background)
            .Id(PanelId);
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
        null => 130f,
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
        float width = Columns.Sum(column => WidthOf(column) + Gap) + Inset * 2f + Lane;
        var titles = new HStack(VerticalAlignment.Center, Gap) { Columns.Select(column => Title(column, column.Path == sorted ? descending : null, colors)) };
        var table = new VStack(HorizontalAlignment.Leading, 0f)
        {
            titles.Padding(Inset, 0f).Frame(height: HierarchyPanel.RowHeight + 4f, minWidth: width, alignment: Alignment.Leading),
            new Rectangle().Fill(colors.Border).Frame(width: width, height: 1f),
            Rows.Count == 0
                ? EditorLook.Note(Records.InCatalog.Count == 0 ? "This catalog has no records yet." : "Nothing fits the filter.").Padding(Inset).Id("catalog-empty")
                : new ScrollView { new LazyVStack<ListedRecord>(Rows, row => new CatalogRow(Records, Table, Clicks, Columns, row), HierarchyPanel.RowHeight) }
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
    .Id(CatalogPanel.TitleId(column.Path));
}

/// <summary>One record of the table. A default is quieter than a value the record's file has.</summary>
internal sealed record CatalogRow(RecordSession Records, CatalogTable Table, RecordClicks Clicks, IReadOnlyList<CatalogColumn> Columns, ListedRecord Listed) : UiView
{
    /// <summary>How much of a value is laid out. No more than this fits in a cell.</summary>
    private const int LongestValue = 60;

    protected override UiView Build()
    {
        string file = Listed.Record.File;
        bool picked = Use(() => Records.Picked.Contains(file));
        var colors = Environment.Theme.Colors;
        var cells = new HStack(VerticalAlignment.Center, CatalogRows.Gap) { Columns.Select(column => Cell(column, picked, colors)) }.Padding(CatalogRows.Inset, 0f);
        return EditorLook.Clickable(
            look => cells.AsRow(HierarchyPanel.RowHeight, picked, look.Hovered, colors),
            () => Clicks.Click(Listed.Record, Table.Files))
        .Semantics(UiRole.Option, Listed.Record.Id, isChecked: picked)
        .ContextMenu(Clicks.Menu(Listed))
        .Id(CatalogPanel.RowId(file));
    }

    private UiView Cell(CatalogColumn column, bool picked, ThemeColors colors)
    {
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
