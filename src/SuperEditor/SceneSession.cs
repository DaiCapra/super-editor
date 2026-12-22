using SuperEditor.Hierarchy;
using SuperEditor.Scenes;
using SuperEditor.SceneView;

namespace SuperEditor;

/// <summary>
/// The scene the editor has open: what its file holds, where everything in it stands, what's selected, how the
/// hierarchy is folded and where the scene view looks from. The files are the only state of the scene itself, so
/// <see cref="Refresh"/> reads them again when they change on disk.
/// </summary>
public sealed class SceneSession
{
    private readonly Dictionary<string, ReadScene> _read = new(StringComparer.Ordinal);
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private IReadOnlyList<HierarchyRow>? _rows;

    /// <summary>
    /// Opens <paramref name="scene"/> from a folder of scenes. When it names none, it's the first scene by name at the
    /// top of the folder, which is more likely a level than what's in a folder under it, such as <c>props/torch</c>.
    /// </summary>
    public SceneSession(SceneFolder? folder = null, string? scene = null)
    {
        Folder = folder;
        Names = folder?.Names() ?? [];
        if ((scene ?? First(Names)) is { } open)
        {
            Open(open);
        }
    }

    private static string? First(IReadOnlyList<string> names) =>
        names.FirstOrDefault(name => !name.Contains(ScenePath.Separator)) ?? names.FirstOrDefault();

    /// <summary>
    /// The session for what the editor was started with: a project's folder, a folder of scenes or a scene file. With
    /// nothing, no scene is open.
    /// </summary>
    public static SceneSession Start(string? path)
    {
        if (path is null)
        {
            return new SceneSession();
        }

        var (folder, scene) = SceneFolder.Locate(path);
        return new SceneSession(folder, scene);
    }

    /// <summary>Where the open scene and the scenes it places are read from, or null when nothing is open.</summary>
    public SceneFolder? Folder { get; }

    /// <summary>The name of every scene in the folder. It's a new list whenever the names change.</summary>
    public IReadOnlyList<string> Names { get; private set; }

    /// <summary>The open scene's name, such as <c>crypt</c>, or null when none is open.</summary>
    public string? Name { get; private set; }

    /// <summary>
    /// The open scene as its file last read. Null when no scene is open, and when the open one's file has never been
    /// readable.
    /// </summary>
    public Scene? Scene { get; private set; }

    /// <summary>Everything the scene view shows and where it stands, with placed scenes laid out.</summary>
    public IReadOnlyList<PlacedEntity> Placed { get; private set; } = [];

    /// <summary>What's wrong with the files that were read, each as <c>file:line: problem</c>.</summary>
    public IReadOnlyList<string> Problems { get; private set; } = [];

    /// <summary>Rises each time the files are read, so what shows the scene knows to look again.</summary>
    public int Revision { get; private set; }

    /// <summary>Rises each time an entity's children are shown or hidden in the hierarchy.</summary>
    public int Folds { get; private set; }

    /// <summary>The path of the selected entity, or null when nothing is selected.</summary>
    public string? Selected { get; private set; }

    /// <summary>The selected entity when it was selected somewhere other than the hierarchy, which then scrolls to it.</summary>
    public string? Revealed { get; private set; }

    /// <summary>Rises each time an entity is revealed, so revealing the same one twice scrolls to it twice.</summary>
    public int Reveals { get; private set; }

    /// <summary>Where the scene view looks from. It's kept here so it outlives the view's picture.</summary>
    public SceneCamera Camera { get; } = new();

    /// <summary>The hierarchy's rows, as the scene and the folding stand.</summary>
    public IReadOnlyList<HierarchyRow> Rows => _rows ??= Scene is null ? [] : HierarchyRows.Of(Scene, _collapsed.Contains);

    /// <summary>Opens another scene of the folder by name, with nothing selected and the camera on all of it.</summary>
    public void Open(string name)
    {
        if (Folder is null)
        {
            throw new InvalidOperationException("A scene can only be opened from a folder of scenes.");
        }

        Name = name;
        Scene = null;
        Selected = null;
        Revealed = null;
        _collapsed.Clear();
        Folds++;
        Load();
        FrameSelection();
    }

    /// <summary>
    /// Reads the files again when any of them changed since it was read, and says whether it did. A file that can't
    /// be read as a scene leaves the last one that could showing, with the problem listed.
    /// </summary>
    public bool Refresh()
    {
        if (Folder is null || Name is null)
        {
            return false;
        }

        foreach (var (name, read) in _read)
        {
            if (FileStamp.Of(Folder.FileOf(name)) != read.Stamp)
            {
                Load();
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Looks for scenes added to the folder or taken from it. The first scene of a project that had none is opened,
    /// as it would have been had it been there from the start.
    /// </summary>
    public void RefreshNames()
    {
        if (Folder?.Names() is not { } names || names.SequenceEqual(Names))
        {
            return;
        }

        Names = names;
        if (Name is null && First(names) is { } first)
        {
            Open(first);
        }
    }

    /// <summary>
    /// Selects the entity at a path, or nothing for null or a path the scene doesn't have. With
    /// <paramref name="reveal"/>, the hierarchy opens its parents and scrolls to it.
    /// </summary>
    public void Select(string? path, bool reveal = false)
    {
        Selected = path is not null && Scene?.Find(path) is not null ? path : null;
        Revealed = null;
        if (!reveal || Selected is null)
        {
            return;
        }

        Revealed = Selected;
        Reveals++;
        for (string? parent = ScenePath.ParentOf(Selected); parent is not null; parent = ScenePath.ParentOf(parent))
        {
            if (_collapsed.Remove(parent))
            {
                Folded();
            }
        }
    }

    /// <summary>Whether an entity's children are hidden in the hierarchy.</summary>
    public bool IsCollapsed(string path) => _collapsed.Contains(path);

    /// <summary>Shows an entity's children in the hierarchy, or hides them when they show.</summary>
    public void Toggle(string path)
    {
        if (!_collapsed.Remove(path))
        {
            _collapsed.Add(path);
        }

        Folded();
    }

    /// <summary>
    /// Selects the row this many below the selected one in the hierarchy, or above it for a negative number, stopping
    /// at the ends. With nothing selected it's the first row going down and the last going up.
    /// </summary>
    public void SelectRow(int step)
    {
        var rows = Rows;
        if (rows.Count == 0 || step == 0)
        {
            return;
        }

        int at = IndexOf(rows, Selected);
        int to = at < 0 ? (step > 0 ? 0 : rows.Count - 1) : Math.Clamp(at + step, 0, rows.Count - 1);
        Select(rows[to].Path, reveal: true);
    }

    /// <summary>
    /// Opens the selected entity in the hierarchy, as the right arrow does in a tree: its children show, and when they
    /// already do, the first of them is selected.
    /// </summary>
    public void OpenSelected()
    {
        if (Selected is not { } path || Scene?.Find(path) is not { Children.Count: > 0 })
        {
            return;
        }

        if (_collapsed.Contains(path))
        {
            Toggle(path);
            return;
        }

        var rows = Rows;
        int at = IndexOf(rows, path);
        if (at >= 0 && at + 1 < rows.Count)
        {
            Select(rows[at + 1].Path, reveal: true);
        }
    }

    /// <summary>
    /// Closes the selected entity in the hierarchy, as the left arrow does in a tree: its children hide, and when it
    /// shows none, its parent is selected.
    /// </summary>
    public void CloseSelected()
    {
        if (Selected is not { } path)
        {
            return;
        }

        if (Scene?.Find(path) is { Children.Count: > 0 } && !_collapsed.Contains(path))
        {
            Toggle(path);
        }
        else if (ScenePath.ParentOf(path) is { } parent)
        {
            Select(parent, reveal: true);
        }
    }

    /// <summary>
    /// Points the camera at the selected entity and everything under it, from far enough to see all of it. With nothing
    /// selected, or a selection that has nothing to show, it's the whole scene.
    /// </summary>
    public void FrameSelection()
    {
        var bounds = Selected is { } path
            ? ScenePlacement.Bounds(Placed, placed => placed.Owner == path || placed.Owner.StartsWith(path + ScenePath.Separator, StringComparison.Ordinal))
            : null;
        if ((bounds ?? ScenePlacement.Bounds(Placed, _ => true)) is { } framed)
        {
            Camera.Frame(framed.Center, framed.Radius);
        }
    }

    private static int IndexOf(IReadOnlyList<HierarchyRow> rows, string? path)
    {
        for (int i = 0; path is not null && i < rows.Count; i++)
        {
            if (rows[i].Path == path)
            {
                return i;
            }
        }

        return -1;
    }

    private void Folded()
    {
        Folds++;
        _rows = null;
    }

    /// <summary>Reads the open scene and every scene it places, and lays them out.</summary>
    private void Load()
    {
        _read.Clear();
        var problems = new List<string>();
        var open = Reading(Name!);
        if (open.Scene is not null)
        {
            Scene = open.Scene;
        }

        if (open.Missing)
        {
            problems.Add($"{FileName(Name!)}: there's no such file in {Folder!.Root}.");
        }

        Placed = Scene is null ? [] : ScenePlacement.Of(Scene, Name, name => Reading(name).Scene, unplaced => problems.Add(Describe(unplaced)));
        foreach (var (name, read) in _read.OrderBy(pair => pair.Key != Name).ThenBy(pair => pair.Key, StringComparer.Ordinal))
        {
            problems.AddRange(read.Problems.Select(problem => $"{FileName(name)}:{problem.Line}: {problem.Message}"));
        }

        Problems = problems;
        if (Selected is not null && Scene?.Find(Selected) is null)
        {
            Selected = null;
            Revealed = null;
        }

        Revision++;
        _rows = null;
    }

    /// <summary>What a scene's file holds, read once for each <see cref="Load"/>.</summary>
    private ReadScene Reading(string name)
    {
        if (_read.TryGetValue(name, out var known))
        {
            return known;
        }

        string file = Folder!.FileOf(name);
        ReadScene read;
        try
        {
            // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
            var stamp = FileStamp.Of(file);
            var reading = stamp == FileStamp.Missing ? new SceneReading(null, []) : SceneReader.Read(File.ReadAllBytes(file));
            read = new ReadScene(stamp, reading.Scene, reading.Problems);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            read = new ReadScene(FileStamp.Unread, null, [new SceneProblem(1, $"The file couldn't be read: {e.Message}")]);
        }

        _read[name] = read;
        return read;
    }

    private string Describe(Unplaced unplaced)
    {
        string placed = unplaced.Entity.PlacedScene!;
        string why = unplaced.Loops
            ? $"places {placed}, which is the scene it's in, so it would never end."
            : Reading(placed).Missing ? $"places {placed}, which isn't among the scenes." : $"places {placed}, which couldn't be read.";

        // An entity inside a placed scene is in another file, which its key says and a line of this file wouldn't.
        return unplaced.Key == unplaced.Entity.Path
            ? $"{FileName(Name!)}:{unplaced.Entity.Line}: \"{unplaced.Entity.Name}\" {why}"
            : $"{FileName(Name!)}: \"{unplaced.Key}\" {why}";
    }

    private static string FileName(string scene) => scene + ".json";

    private sealed record ReadScene(FileStamp Stamp, Scene? Scene, IReadOnlyList<SceneProblem> Problems)
    {
        public bool Missing => Stamp == FileStamp.Missing;
    }

    /// <summary>When a file was last written and how long it is, which together say whether it changed.</summary>
    private readonly record struct FileStamp(DateTime Written, long Length)
    {
        public static FileStamp Missing { get; } = new(default, -1);

        /// <summary>The stamp of a file that was there and couldn't be read. No file has it, so it's read again.</summary>
        public static FileStamp Unread { get; } = new(default, -2);

        public static FileStamp Of(string file)
        {
            var info = new FileInfo(file);
            return info.Exists ? new FileStamp(info.LastWriteTimeUtc, info.Length) : Missing;
        }
    }
}
