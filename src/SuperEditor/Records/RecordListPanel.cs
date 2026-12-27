using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Records;

/// <summary>
/// The project's records as a list, beside the table of one catalog: each catalog with
/// its records under it. A click on a record selects it, and one on a catalog
/// shows it as the table, or folds it when it is that already.
/// </summary>
public sealed record RecordListPanel(RecordSession Records, RecordNames Names, RecordClicks Clicks) : UiView
{
    /// <summary>The id of the button that adds a record.</summary>
    public const string AddId = "record-add";

    /// <summary>The id of the field a record's id is typed in.</summary>
    public const string NameId = "record-name";

    /// <summary>The id of the row for the record in a file.</summary>
    public static string RowId(string file) => "record:" + file;

    /// <summary>The id of a catalog's row.</summary>
    public static string CatalogId(string catalog) => "catalog:" + catalog;

    protected override UiView Build()
    {
        var rows = Use(() => Records.Rows);
        int reveals = Use(() => Records.Reveals);
        var content = rows.Count == 0 ? Note() : EditorLook.Rows(
            rows,
            row => new RecordRowView(Records, Names, Clicks, row),
            row => row.Listed is { } listed && listed.Record.File == Records.Revealed,
            reveals).Stretched();
        return EditorLook.Panel(content, Environment.Theme.Colors).Id("records");
    }

    private UiView Note()
    {
        string text = Records.HasProject
            ? "This project has no catalogs yet. Run the game from its source once, which writes a schema for each."
            : "No project is open.";
        return EditorLook.Note(text, 13f).Padding(12f).Id("records-note");
    }
}

/// <summary>The button that adds a record to the catalog that shows, at the end of the line with the tab.</summary>
internal sealed record AddRecord(RecordSession Records, RecordNames Names) : UiView
{
    protected override UiView Build()
    {
        string? catalog = Use(() => Records.Catalog);

        // A button keeps the keyboard after a click. Another one while an id is typed doesn't have it.
        bool naming = Use(() => Names.Renaming is not null);
        return catalog is null ? new Spacer().Frame(0f, 0f) : new HStack
        {
            new Button("Add", () => Names.Add(catalog)) { Style = ButtonStyle.Secondary }
                .ControlSize(ControlSize.Small)
                .Tooltip(EditorLook.Tip($"Add a record to {catalog}", Environment.Theme.Colors))
                .Id(RecordListPanel.AddId),
        }
        .Id(naming);
    }
}

/// <summary>One row of the list: a catalog with how much it has, or a record.</summary>
internal sealed record RecordRowView(RecordSession Records, RecordNames Names, RecordClicks Clicks, RecordRow Row) : UiView
{
    private const float ArrowWidth = 18f;
    private const float RecordIndent = 30f;

    protected override UiView Build() => Row.Listed is { } listed ? Record(listed) : Catalog();

    private UiView Catalog()
    {
        var colors = Environment.Theme.Colors;
        return EditorLook.Clickable(look => Line(
            new HStack(VerticalAlignment.Center, 6f)
            {
                new Icon(Row.Open ? IconName.ChevronDown : IconName.ChevronRight).FontSize(12f).Foreground(colors.MutedForeground).Frame(width: ArrowWidth),
                new Text(Row.Catalog).FontSize(13f).Weight(FontWeight.SemiBold).Foreground(EditorLook.RowInk(false, colors)).LineLimit(1),
                new Text(Row.Count.ToString()).FontSize(12f).Foreground(colors.MutedForeground),
            },
            6f,
            selected: false,
            look.Hovered), () => Records.Choose(Row.Catalog))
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
            return Line(new NameField(Names, record.Id, RecordListPanel.NameId), RecordIndent, selected, hovered: false).Id(RecordListPanel.RowId(record.File));
        }

        return EditorLook.Clickable(
            look => Line(new Text(record.Id).FontSize(13f).Foreground(ink).LineLimit(1), RecordIndent, selected, look.Hovered),
            () => Clicks.Click(record, Records.Files))
        .Semantics(UiRole.Option, record.Id, isChecked: selected)
        .ContextMenu(Clicks.Menu(listed))
        .Id(RecordListPanel.RowId(record.File));
    }

    private UiView Line(UiView content, float indent, bool selected, bool hovered) => content
        .Padding(0f, 8f, 0f, indent)
        .AsRow(HierarchyPanel.RowHeight, selected, hovered, Environment.Theme.Colors);
}
