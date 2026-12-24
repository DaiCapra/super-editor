using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Records;

/// <summary>
/// The project's records, along the left of the window where the hierarchy is while the scene shows: each catalog with
/// its records under it. A click on a record selects it, and one on a catalog
/// shows it as the table, or folds it when it is that already.
/// </summary>
public sealed record RecordListPanel(RecordSession Records, RecordNames Names, RecordClicks Clicks) : UiView
{
    /// <summary>The id of the button that adds a record.</summary>
    public const string AddId = "record-add";

    /// <summary>The id of the field a record's id is typed in.</summary>
    public const string NameId = "record-name";

    /// <summary>How many rows stay in sight above one the list scrolls to, so what it's under shows too.</summary>
    private const int RowsAbove = 3;

    /// <summary>The id of the row for the record in a file.</summary>
    public static string RowId(string file) => "record:" + file;

    /// <summary>The id of a catalog's row.</summary>
    public static string CatalogId(string catalog) => "catalog:" + catalog;

    protected override UiView Build()
    {
        var rows = Use(() => Records.Rows);
        int reveals = Use(() => Records.Reveals);
        string? catalog = Use(() => Records.Catalog);
        bool naming = Use(() => Names.Renaming is not null);
        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            // A button keeps the keyboard after a click. Another one while an id is typed doesn't have it.
            Header(catalog).Id(naming),
            new Divider(),
            rows.Count == 0 ? Note() : List(rows, reveals),
        }
        .Frame(width: EditorLayout.HierarchyWidth, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
        .Background(Environment.Theme.Colors.Surface)
        .Id("records");
    }

    private UiView Header(string? catalog)
    {
        var row = new HStack(VerticalAlignment.Center, 8f) { new SideTabs(Records), new Spacer() };
        if (catalog is not null)
        {
            row.Add(new Button("Add", () => Names.Add(catalog)) { Style = ButtonStyle.Secondary }
                .ControlSize(ControlSize.Small)
                .Tooltip(EditorLook.Tip($"Add a record to {catalog}", Environment.Theme.Colors))
                .Id(AddId));
        }

        return row.Padding(0f, 6f, 0f, 12f).Frame(height: HierarchyPanel.HeaderHeight, maxWidth: UiExtensions.Infinity);
    }

    private UiView Note()
    {
        string text = Records.HasProject
            ? "This project has no catalogs yet. Run the game from its source once, which writes a schema for each."
            : "No project is open.";
        return new Text(text).FontSize(13f).Foreground(Tone.Muted).Padding(12f).Id("records-note");
    }

    private UiView List(IReadOnlyList<RecordRow> rows, int reveals) => new ScrollView(Offset: RevealOffset(rows, reveals))
    {
        new LazyVStack<RecordRow>(rows, row => new RecordRowView(Records, Names, Clicks, row), HierarchyPanel.RowHeight),
    }
    .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading);

    /// <summary>
    /// How far down the list is scrolled to show the record that was selected with the keys, or null when none was. A
    /// scroll view goes to its offset only when the number is another one, so every second one is a hair further down.
    /// </summary>
    private float? RevealOffset(IReadOnlyList<RecordRow> rows, int reveals)
    {
        if (Records.Revealed is not { } file)
        {
            return null;
        }

        int at = rows.ToList().FindIndex(row => row.Listed?.Record.File == file);
        return at < 0 ? null : MathF.Max(at - RowsAbove, 0) * HierarchyPanel.RowHeight + (reveals % 2) * 0.01f;
    }
}

/// <summary>One row of the list: a catalog with how much it has, or a record.</summary>
internal sealed record RecordRowView(RecordSession Records, RecordNames Names, RecordClicks Clicks, RecordRow Row) : UiView
{
    private const float ArrowWidth = 18f;
    private const float RecordIndent = 24f;

    protected override UiView Build() => Row.Listed is { } listed ? Record(listed) : Catalog();

    private UiView Catalog()
    {
        var colors = Environment.Theme.Colors;
        return new Pressable(look => Line(
            new HStack(VerticalAlignment.Center, 6f)
            {
                new Icon(Row.Open ? IconName.ChevronDown : IconName.ChevronRight).FontSize(12f).Foreground(colors.MutedForeground).Frame(width: ArrowWidth),
                new Text(Row.Catalog).FontSize(13f).Weight(FontWeight.SemiBold).Foreground(EditorLook.RowInk(false, colors)).LineLimit(1),
                new Text(Row.Count.ToString()).FontSize(12f).Foreground(colors.MutedForeground),
            },
            6f,
            selected: false,
            look.Hovered), () => Records.Choose(Row.Catalog))
        {
            Focusable = false,
        }
        .ContextMenu([new MenuItem("Add a record", () => Names.Add(Row.Catalog))])
        .Semantics(UiRole.Disclosure, Row.Catalog, isChecked: Row.Open)
        .Id(RecordListPanel.CatalogId(Row.Catalog));
    }

    private UiView Record(ListedRecord listed)
    {
        var record = listed.Record;
        bool selected = Use(() => Records.Picked.Contains(record.File));
        var colors = Environment.Theme.Colors;
        var ink = listed.Readable ? EditorLook.RowInk(selected, colors) : colors.Warning;
        if (Use(() => Names.Renaming == record.File))
        {
            return Line(new NameField(Names, record.Id, RecordListPanel.NameId), 6f + RecordIndent, selected, hovered: false).Id(RecordListPanel.RowId(record.File));
        }

        return new Pressable(
            look => Line(new Text(record.Id).FontSize(13f).Foreground(ink).LineLimit(1), 6f + RecordIndent, selected, look.Hovered),
            () => Clicks.Click(record, Records.Rows.Select(row => row.Listed?.Record.File).OfType<string>()))
        {
            Focusable = false,
        }
        .Semantics(UiRole.Option, record.Id, isChecked: selected)
        .ContextMenu(Clicks.Menu(listed))
        .Id(RecordListPanel.RowId(record.File));
    }

    private UiView Line(UiView content, float indent, bool selected, bool hovered) => content
        .Padding(0f, 8f, 0f, indent)
        .Frame(height: HierarchyPanel.RowHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
        .Background(EditorLook.RowFill(selected, hovered, Environment.Theme.Colors));
}
