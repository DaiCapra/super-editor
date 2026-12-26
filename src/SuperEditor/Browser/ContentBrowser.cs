using Super;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Hierarchy;
using SuperEditor.Records;
using SuperEditor.Remembering;

namespace SuperEditor.Browser;

/// <summary>One row of the content browser's tree of folders.</summary>
/// <param name="Path">The folder's path from the content folder, which itself is an empty text.</param>
public sealed record FolderRow(string Path, int Depth, bool HasChildren, bool Open)
{
    public string Name => Path.Length == 0 ? RecordFolder.ContentFolder : Path[(Path.LastIndexOf('/') + 1)..];
}

/// <summary>How the content browser looked, kept between runs.</summary>
public sealed class KeptBrowser
{
    /// <summary>How big the files show, from 0 for a list to 1 for the biggest tiles.</summary>
    public float Size { get; set; } = 0.4f;
}

/// <summary>
/// The content browser: which of the project's folders is open, what's in it, what's selected there and how it's shown.
/// The files are the only state of the project, so the folders are looked through again while it shows. It only looks, and
/// opens a scene or a record where that's edited.
/// </summary>
/// <param name="kept">How it looked before. Without it, it starts with the defaults and nothing is kept.</param>
public sealed class ContentBrowser(SceneSession session, RecordSession records, Remembered<KeptBrowser>? kept = null)
{
    /// <summary>The kinds of file that can be asked for.</summary>
    public static readonly IReadOnlyList<FileKind> Kinds = [FileKind.Model, FileKind.Texture, FileKind.Sound, FileKind.Scene, FileKind.Record, FileKind.Font];

    /// <summary>How long after a click another one opens what was clicked, in ticks at 60 a second.</summary>
    private const int DoubleClick = 24;

    private const float SmallestTile = 72f;
    private const float BiggestTile = 208f;

    private readonly Remembered<KeptBrowser> _kept = kept ?? new Remembered<KeptBrowser>();
    private readonly ContentFolder? _content = records.Folder is { } folder ? new ContentFolder(ProjectFolder.Of(session.Folder!), folder) : null;

    /// <summary>The folders whose own folders show in the tree.</summary>
    private readonly HashSet<string> _opened = new(StringComparer.Ordinal) { "" };

    private IReadOnlyList<string> _folders = [];
    private int _sceneReveals = session.Reveals;
    private (string Path, long Tick)? _clicked;
    private long _tick;
    private int _doubleClick = DoubleClick;

    /// <summary>Whether a project is open, which can have content.</summary>
    public bool HasProject => _content is not null;

    /// <summary>Whether the content browser shows in place of the open scene.</summary>
    public bool Showing { get; private set; }

    /// <summary>The tree's rows, those under a closed folder left out. There are none when the project has no content folder.</summary>
    public IReadOnlyList<FolderRow> Rows { get; private set; } = [];

    /// <summary>The open folder's path from the content folder, which itself is an empty text.</summary>
    public string Folder { get; private set; } = "";

    /// <summary>
    /// What shows of the open folder, folders first and by name. With a filter it's the files that fit it, also those in
    /// the folders under it. It's a new list whenever it changes.
    /// </summary>
    public IReadOnlyList<ContentItem> Items { get; private set; } = [];

    /// <summary>The kinds of file that are asked for, or none for everything. It's another set each time it changes.</summary>
    public IReadOnlySet<FileKind> Filter { get; private set; } = new HashSet<FileKind>();

    /// <summary>The path of the selected file or folder, or null when none is.</summary>
    public string? Selected { get; private set; }

    /// <summary>What's selected, or null when nothing is.</summary>
    public ContentItem? Item => Selected is { } path ? Items.FirstOrDefault(item => item.Path == path) : null;

    /// <summary>Whether the selected file shows large, over everything else. That ends when nothing is selected or the files go away.</summary>
    public bool Large { get; private set; }

    /// <summary>Rises when something is selected other than by a click, which then is scrolled to.</summary>
    public int Reveals { get; private set; }

    /// <summary>How big the files show, from 0 for a list to 1 for the biggest tiles.</summary>
    public float Size
    {
        get => float.IsNaN(_kept.Value.Size) ? 0f : Math.Clamp(_kept.Value.Size, 0f, 1f);
        set => _kept.Change(look => look.Size = value);
    }

    /// <summary>Whether the files show as a list, a row each, and not as tiles.</summary>
    public bool IsList => Size <= 0f;

    /// <summary>How wide the room for the files is, which decides how many tiles are beside each other.</summary>
    public float Width { get; set; } = SmallestTile;

    /// <summary>How many are beside each other.</summary>
    public int Columns => IsList ? 1 : Math.Max(1, (int)(Width / (SmallestTile + Size * (BiggestTile - SmallestTile))));

    /// <summary>How long the editor has run, in seconds, as of the last tick.</summary>
    internal double Seconds { get; private set; }

    /// <summary>Shows the content browser, or puts it away.</summary>
    public void Show(bool on)
    {
        Showing = on;
        Large &= on;
        if (on)
        {
            Refresh();
        }
    }

    /// <summary>Opens a folder, with nothing in it selected. One that isn't there opens the nearest one above it that is.</summary>
    public void Enter(string folder)
    {
        Folder = folder;
        Select(null);
        for (string above = ContentFolder.Above(folder); above.Length > 0; above = ContentFolder.Above(above))
        {
            _opened.Add(above);
        }

        Refresh();
    }

    /// <summary>Opens the folder the open one is in, with that one selected.</summary>
    public void Up()
    {
        string from = Folder;
        if (from.Length > 0)
        {
            Enter(ContentFolder.Above(from));
            Select(from, reveal: true);
        }
    }

    /// <summary>Selects what's at a path in the open folder, or nothing.</summary>
    public void Select(string? path, bool reveal = false)
    {
        Selected = Items.Any(item => item.Path == path) ? path : null;
        Large &= Selected is not null;
        if (reveal && Selected is not null)
        {
            Reveals++;
        }
    }

    /// <summary>Shows the selected file large, or no longer.</summary>
    public void Enlarge(bool on) => Large = on && Showing && Selected is not null;

    /// <summary>What a click does: the first selects, and a second soon after opens.</summary>
    public void Click(ContentItem item)
    {
        bool again = _clicked is { } last && last.Path == item.Path && _tick - last.Tick <= _doubleClick;
        _clicked = again ? null : (item.Path, _tick);
        Select(item.Path);
        if (again)
        {
            Open(item);
        }
    }

    /// <summary>Whether there's somewhere to open this.</summary>
    public static bool CanOpen(ContentItem item) => item.Kind is FileKind.Folder or FileKind.Scene or FileKind.Record || CanPreview(item);

    /// <summary>Whether there's something to show of the file itself.</summary>
    public static bool CanPreview(ContentItem item) => item.Kind is FileKind.Model or FileKind.Texture or FileKind.Sound;

    /// <summary>Where something in the content folder is on disk.</summary>
    internal string FileOf(ContentItem item) => ProjectFolder.Of(session.Folder!).FileOf(ContentFolder.InProject(item.Path));

    /// <summary>Every file in the content folder, in no order, or none while that can't be read.</summary>
    public IReadOnlyList<ContentItem> All()
    {
        IReadOnlyList<ContentItem> all = [];
        TextFiles.Try(() => all = _content is not null && _content.Folders().Count > 0 ? [.. _content.Under("")] : []);
        return all;
    }

    /// <summary>Shows the files with this one selected, in the folder it's in.</summary>
    public void Reveal(string path)
    {
        Filter = new HashSet<FileKind>();
        Show(true);
        Enter(ContentFolder.Above(path));
        Select(path, reveal: true);
    }

    /// <summary>Opens a folder here, a scene in the scene view, a record in its form, and shows a model, a texture or a sound large. Anything else has nowhere to open.</summary>
    public void Open(ContentItem item)
    {
        switch (item.Kind)
        {
            case FileKind.Folder:
                Enter(item.Path);
                break;
            case FileKind.Record:
                records.RevealFile(ContentFolder.InProject(item.Path));
                Show(false);
                break;
            case FileKind.Scene:
                string scene = session.Folder!.NameOf(ProjectFolder.Of(session.Folder).FileOf(ContentFolder.InProject(item.Path)));
                if (scene != session.Name)
                {
                    session.Open(scene);
                }

                Show(false);
                break;
            case FileKind.Model or FileKind.Texture or FileKind.Sound:
                Select(item.Path);
                Enlarge(true);
                break;
        }
    }

    /// <summary>Asks for a kind of file too, or no longer.</summary>
    public void Toggle(FileKind kind)
    {
        var filter = Filter.ToHashSet();
        filter.SymmetricExceptWith([kind]);
        Filter = filter;
        Refresh();
    }

    /// <summary>Shows a folder's own folders in the tree, or hides them.</summary>
    public void Fold(string folder)
    {
        _opened.SymmetricExceptWith([folder]);
        MakeRows();
    }

    /// <summary>
    /// Moves the selection by this many places. From the last row but one, a step down past the end of a shorter last row
    /// goes to its last one.
    /// </summary>
    public void Step(int by)
    {
        int at = Items.ToList().FindIndex(item => item.Path == Selected);
        int last = Items.Count - 1;
        int to = at < 0 ? (by > 0 ? 0 : last) : at + by;
        if (to > last && at / Columns < last / Columns)
        {
            to = last;
        }

        if (to >= 0 && to <= last)
        {
            Select(Items[to].Path, reveal: true);
        }
    }

    /// <summary>
    /// Keeps the time for telling two clicks from a double one, and puts the browser away when something else asks to be
    /// seen: a record, the running game, or an entity picked in the scene.
    /// </summary>
    public void Follow(GameTime time, bool othersShow)
    {
        _tick = time.Tick;
        Seconds = time.TotalSeconds;
        _doubleClick = time.Scaled(DoubleClick);
        if (othersShow || session.Reveals != _sceneReveals)
        {
            Show(false);
        }

        _sceneReveals = session.Reveals;
    }

    /// <summary>Looks through the folders again while they show. When one goes away meanwhile, the next look finds what's there then.</summary>
    public void Refresh()
    {
        if (Showing && _content is not null)
        {
            TextFiles.Try(() => Look(_content));
        }
    }

    private void Look(ContentFolder content)
    {
        var folders = content.Folders();
        _folders = folders;
        while (Folder.Length > 0 && !folders.Contains(Folder))
        {
            Folder = ContentFolder.Above(Folder);
        }

        MakeRows();
        var found = folders.Count == 0 ? []
            : Filter.Count == 0 ? content.In(Folder)
            : content.Under(Folder).Where(item => Filter.Contains(item.Kind));
        ContentItem[] items =
        [
            .. found
                .OrderByDescending(item => item.Kind == FileKind.Folder)
                .ThenBy(item => item.Name, HierarchyRows.ByName)
                .ThenBy(item => item.Path, StringComparer.Ordinal),
        ];
        if (!items.SequenceEqual(Items))
        {
            Items = items;
        }

        Select(Selected);
    }

    private void MakeRows()
    {
        var under = _folders.Where(folder => folder.Length > 0).OrderBy(folder => folder, HierarchyRows.ByName).ToLookup(ContentFolder.Above);
        var rows = new List<FolderRow>();
        if (_folders.Count > 0)
        {
            Add("", 0);
        }

        if (!rows.SequenceEqual(Rows))
        {
            Rows = rows;
        }

        void Add(string folder, int depth)
        {
            bool open = _opened.Contains(folder);
            rows.Add(new FolderRow(folder, depth, under.Contains(folder), open));
            foreach (string inside in open ? under[folder] : [])
            {
                Add(inside, depth + 1);
            }
        }
    }
}
