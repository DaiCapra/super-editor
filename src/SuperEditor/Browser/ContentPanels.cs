using Super.Ui;
using SuperEditor.Fonts;
using SuperEditor.Hierarchy;

namespace SuperEditor.Browser;

/// <summary>The project's content folders as a tree, beside what's in the open one.</summary>
public sealed record FolderTreePanel(ContentBrowser Files) : UiView
{
    /// <summary>The id of a folder's row. The content folder itself is an empty text.</summary>
    public static string RowId(string folder) => "folder:" + folder;

    /// <summary>The id of the arrow that shows and hides a folder's own folders.</summary>
    public static string ArrowId(string folder) => "folder-fold:" + folder;

    protected override UiView Build()
    {
        var rows = Use(() => Files.Rows);
        var content = rows.Count == 0
            ? EditorLook.Note(Files.HasProject ? "No content folder." : "No project open.", 13f).Padding(12f).Id("folders-note")
            : EditorLook.Rows(rows, row => new FolderRowView(Files, row), _ => false, 0).Stretched();
        return EditorLook.Panel(content, Environment.Theme.Colors).Id("folders");
    }
}

/// <summary>One folder's row in the tree.</summary>
internal sealed record FolderRowView(ContentBrowser Files, FolderRow Row) : UiView
{
    private const float Indent = 14f;
    private const float ArrowWidth = 18f;
    private const float GlyphSize = 14f;

    protected override UiView Build()
    {
        bool open = Use(() => Files.Folder == Row.Path);
        var colors = Environment.Theme.Colors;
        return EditorLook.Clickable(
            look => new HStack(VerticalAlignment.Center, 6f)
            {
                Row.HasChildren ? TreeRow.Arrow(Row.Name, Row.Open, open, () => Files.Fold(Row.Path), colors).Id(FolderTreePanel.ArrowId(Row.Path)) : new VStack().Frame(width: ArrowWidth),
                FileLook.Glyph(FileKind.Folder, GlyphSize),
                new Text(Row.Name).FontSize(13f).Foreground(EditorLook.RowInk(open, colors)).LineLimit(1),
            }
            .Padding(0f, 8f, 0f, 6f + Row.Depth * Indent)
            .AsRow(HierarchyPanel.RowHeight, open, look.Hovered, colors),
            () => Files.Enter(Row.Path))
        .Semantics(UiRole.Option, Row.Name, isChecked: open)
        .Id(FolderTreePanel.RowId(Row.Path));
    }
}

/// <summary>
/// What's in the open folder: as a list or as
/// tiles, as big as the slider says. A click selects, and a double click or Enter opens. The buttons under the folder's
/// name ask for one kind of file or several, and then those in the folders under it show too.
/// </summary>
public sealed record ContentGridPanel(ContentBrowser Files, FileEdits Edits, Thumbnails Thumbnails) : UiView
{
    public const string SizeId = "files-size";
    public const string CountId = "files-count";
    public const string NewId = "files-new";

    /// <summary>The id of the field that a file's name is typed in.</summary>
    public const string NameId = "file-name-field";

    private const float Inset = 12f;
    private const float SliderWidth = 120f;

    /// <summary>The room at the right end that the scroll bar can have.</summary>
    private const float Lane = 14f;

    /// <summary>How tall the name under a tile's drawing can be, which is two lines.</summary>
    private const float NameHeight = 36f;

    /// <summary>The id of a file's or a folder's tile or row, by its path from the content folder.</summary>
    public static string ItemId(string path) => "file:" + path;

    /// <summary>The id of the picture on a file's tile, which is only there when it shows one and not a drawing.</summary>
    public static string PictureId(string path) => "file-picture:" + path;

    /// <summary>The id of the button that asks for a kind of file.</summary>
    public static string FilterId(FileKind kind) => "files-filter:" + kind;

    /// <summary>The id of the part of the open folder's path that opens this folder.</summary>
    public static string PathId(string folder) => "files-path:" + folder;

    /// <summary>The room the files have beside each other in a panel this wide.</summary>
    public static float RoomIn(float width) => width - Inset * 2f - Lane;

    protected override UiView Build()
    {
        var items = Use(() => Files.Items);
        string folder = Use(() => Files.Folder);
        var filter = Use(() => Files.Filter);
        float size = Use(() => Files.Size);
        int columns = Use(() => Files.Columns);
        float width = Use(() => Files.Width);
        int reveals = Use(() => Files.Reveals);
        var colors = Environment.Theme.Colors;
        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            new HStack(VerticalAlignment.Center, 10f)
            {
                PathOf(folder, colors),
                new Spacer(),
                new Menu("New", Additions()).SmallControls(Environment.Theme, 22f, 12f).Id(NewId),
                EditorLook.Note(items.Count == 1 ? "1 item" : $"{items.Count} items").LineLimit(1).Id(CountId),
                new Slider(size, next => Files.Size = next) { Step = 0.1f, Label = "Size of the files" }.Frame(width: SliderWidth).Id(SizeId),
            }
            .AsHeader()
            .Background(colors.Surface),
            new HStack(VerticalAlignment.Center, 2f) { ContentBrowser.Kinds.Select(kind => Asked(kind, filter.Contains(kind), colors)) }
                .Padding(0f, 0f, 4f, 4f).Frame(height: 30f, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
                .Background(colors.Surface),
            new Divider(),
            items.Count == 0
                ? EditorLook.Note(Files.Rows.Count == 0 ? "No content." : filter.Count > 0 ? "No matches." : "Empty folder.", 13f).Padding(Inset).Id("files-note")
                : Lines(items, columns, width, reveals).Padding(8f, 0f, 0f, Inset).Id((folder, filter)),
        }
        .Stretched()
        .Background(colors.Background)
        .Id("files");
    }

    private MenuItem[] Additions() =>
    [
        new MenuItem("New prefab", () => Edits.Add(prefab: true)) { Disabled = !Files.HasProject },
        new MenuItem("New scene", () => Edits.Add(prefab: false)) { Disabled = !Files.HasProject },
    ];

    /// <summary>The open folder's path, where a click on a part opens that folder.</summary>
    private UiView PathOf(string folder, ThemeColors colors)
    {
        var path = new HStack(VerticalAlignment.Center, 6f) { Part("", colors) };
        foreach (string part in ContentFolder.DownTo(folder))
        {
            path.Add(new Icon(IconName.ChevronRight).FontSize(10f).Foreground(colors.MutedForeground));
            path.Add(Part(part, colors));
        }

        return path;
    }

    private UiView Part(string folder, ThemeColors colors)
    {
        string name = new FolderRow(folder, 0, false, false).Name;
        return EditorLook.Clickable(
            look => new Text(name).AsTitle(13f).LineLimit(1).Foreground(look.Hovered || folder == Files.Folder ? colors.Foreground : colors.MutedForeground),
            () => Files.Enter(folder))
        .Semantics(UiRole.Button, name)
        .Id(PathId(folder));
    }

    private UiView Asked(FileKind kind, bool on, ThemeColors colors)
    {
        string name = FileLook.NameOf(kind).Many;
        return EditorLook.Clickable(
            look => new HStack(VerticalAlignment.Center, 5f)
            {
                FileLook.Glyph(kind, 12f),
                new Text(name).FontSize(12f).LineLimit(1).Foreground(on || look.Hovered ? colors.Foreground : colors.MutedForeground),
            }
            .Padding(8f, 0f)
            .Frame(height: 22f)
            .Background(on ? EditorLook.Accent : look.Hovered ? colors.Hover : default)
            .CornerRadius(4f),
            () => Files.Toggle(kind))
        .Semantics(UiRole.Checkbox, name, isChecked: on)
        .Id(FilterId(kind));
    }

    /// <summary>The files in lines of as many as fit beside each other. Only the lines near what shows are made.</summary>
    private UiView Lines(IReadOnlyList<ContentItem> items, int columns, float width, int reveals)
    {
        float tile = width / columns;
        bool list = Files.IsList;
        float height = list ? HierarchyPanel.RowHeight : FileTile.GlyphOf(tile) + NameHeight + FileTile.Inset * 3f;
        var lines = items.Chunk(columns).ToDictionary(line => line[0].Path);
        int at = items.ToList().FindIndex(item => item.Path == Files.Selected);

        // As with the rows of a list, the same place twice is asked for a hair further down the second time.
        float? offset = reveals == 0 || at < 0 ? null : MathF.Max(at / columns - 1, 0) * height + (reveals % 2) * 0.01f;
        UiView Line(string first) => list
            ? new FileLine(Files, Edits, lines[first][0])
            : new HStack(VerticalAlignment.Top, 0f) { lines[first].Select(item => new FileTile(Files, Edits, Thumbnails, item, tile, height)) };
        return new ScrollView(Offset: offset) { new LazyVStack<string>([.. lines.Values.Select(line => line[0].Path)], Line, height) }.Stretched();
    }
}
