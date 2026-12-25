using System.Numerics;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;
using SuperEditor.Scenes;
using SuperEditor.SceneView;

namespace SuperEditor;

/// <summary>A position being tried on an entity of the open scene, such as while it's dragged, which no file has.</summary>
/// <param name="Path">The entity's path in the open scene.</param>
/// <param name="Position">The position, counted from the entity's parent as its file would have it.</param>
public sealed record TriedPosition(string Path, Vector3 Position);

/// <summary>
/// The scene the editor has open: what its file holds, where everything in it stands, what's selected, how the
/// hierarchy is folded and where the scene view looks from. The files are the only state of the scene itself, so
/// <see cref="Refresh"/> reads them again when they change on disk.
/// </summary>
public sealed class SceneSession
{
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);

    /// <summary>The entities that place a scene and show what's in it. They start closed, as a level can place hundreds.</summary>
    private readonly HashSet<string> _openedPlaced = new(StringComparer.Ordinal);
    private IReadOnlyList<HierarchyRow>? _rows;

    /// <summary>What the open scene's files last held, or null when none is open.</summary>
    private SceneFiles? _files;

    /// <summary>Where everything stands as the files have it, whatever is being tried.</summary>
    private IReadOnlyList<PlacedEntity> LaidOut => _files?.Placed ?? [];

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
    public Scene? Scene => _files?.Scene;

    /// <summary>
    /// The open scene with every scene it places laid in it, or null when <see cref="Scene"/> is. An entity that takes the
    /// place of the one it places has a transform and a model from there, which its own file needn't write.
    /// </summary>
    public WholeScene? Whole => _files?.Whole;

    /// <summary>
    /// Everything the scene view shows and where it stands, with placed scenes laid out and what's <see cref="Tried"/>
    /// where it's tried. It's a new list whenever any of that changes. Between two readings of the files it holds the
    /// same entities in the same order, whatever is tried.
    /// </summary>
    public IReadOnlyList<PlacedEntity> Placed { get; private set; } = [];

    /// <summary>
    /// The position being tried on an entity, or null when none is. <see cref="Placed"/> shows it, and
    /// <see cref="Scene"/> and the files don't have it.
    /// </summary>
    public TriedPosition? Tried { get; private set; }

    /// <summary>What's wrong with the files that were read, each as <c>file:line: problem</c>.</summary>
    public IReadOnlyList<string> Problems => _files?.Problems ?? [];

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
    public IReadOnlyList<HierarchyRow> Rows => _rows ??= Scene is null ? [] : HierarchyRows.Of(Shown!, IsCollapsed, Scene);

    /// <summary>The scene with what it places laid out in it, which is what the hierarchy lists, or the file alone.</summary>
    private Scene? Shown => Whole?.Scene ?? Scene;

    /// <summary>Opens another scene of the folder by name, with nothing selected and the camera on all of it.</summary>
    public void Open(string name)
    {
        if (Folder is null)
        {
            throw new InvalidOperationException("A scene can only be opened from a folder of scenes.");
        }

        StopTrying();
        Select(null);
        Name = name;
        _files = null;
        _collapsed.Clear();
        _openedPlaced.Clear();
        Folded();
        Load();
        FrameAll();
    }

    /// <summary>
    /// Reads the files again when any of them changed since it was read, and says whether it did. A file that can't
    /// be read as a scene leaves the last one that could showing, with the problem listed.
    /// </summary>
    public bool Refresh()
    {
        if (_files is null || !_files.Changed())
        {
            return false;
        }

        Load();
        return true;
    }

    /// <summary>
    /// Reads the files again whether they look changed or not. A command that has just written one calls this, as two
    /// writes close together can leave a file with the time and the length it had.
    /// </summary>
    /// <param name="moved">
    /// The entity the command gave another path. It stays selected when it was, and folded in the hierarchy as it was.
    /// </param>
    public void Reload(EntityMove? moved = null)
    {
        if (_files is null)
        {
            return;
        }

        string? selected = Selected;
        if (moved is not null && moved.Scene == Name)
        {
            selected = selected is null ? null : moved.Moved(selected) ?? selected;
            foreach (var folds in new[] { _collapsed, _openedPlaced })
            {
                string[] paths = [.. folds.Select(path => moved.Moved(path) ?? path)];
                folds.Clear();
                folds.UnionWith(paths);
            }
        }

        Load();
        if (selected is not null && selected != Selected)
        {
            Select(selected);
        }
    }

    /// <summary>
    /// Shows an entity at another position, counted from its parent, with everything under it moved along, until
    /// something else is tried or <see cref="StopTrying"/>. No file is touched, and reading the files again in between
    /// doesn't end it. It's false, and nothing is tried, when the scene has no entity with a transform at the path.
    /// </summary>
    public bool Try(string path, Vector3 position)
    {
        if (Whole?.Scene.Find(path) is not { HasTransform: true })
        {
            StopTrying();
            return false;
        }

        var tried = new TriedPosition(path, position);
        if (tried != Tried)
        {
            Tried = tried;
            Placed = ScenePlacement.Moved(LaidOut, path, position);
        }

        return true;
    }

    /// <summary>Shows everything where the files have it again.</summary>
    public void StopTrying()
    {
        Tried = null;
        Placed = LaidOut;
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
        Revealed = reveal ? Selected : null;
        if (Revealed is { } revealed)
        {
            Reveals++;
            int opened = _collapsed.RemoveWhere(folded => ScenePath.IsUnder(revealed, folded));
            for (string? above = ScenePath.ParentOf(revealed); above is not null; above = ScenePath.ParentOf(above))
            {
                opened += Places(above) && _openedPlaced.Add(above) ? 1 : 0;
            }

            if (opened > 0)
            {
                Folded();
            }
        }
    }

    /// <summary>
    /// Selects an entity of the scene in a file, such as <c>content/scenes/crypt.json</c>, and opens that scene when
    /// another one is open. It's false, and nothing changes, when the file is no scene of the project.
    /// </summary>
    public bool RevealFile(string file, string? entity)
    {
        if (Folder?.NameOf(Path.Combine(ProjectFolder.Of(Folder).Root, file)) is not { } name || !Names.Contains(name))
        {
            return false;
        }

        if (name != Name)
        {
            Open(name);
        }

        Select(entity, reveal: true);
        return true;
    }

    /// <summary>Whether an entity's children are hidden in the hierarchy.</summary>
    public bool IsCollapsed(string path) => Places(path) ? !_openedPlaced.Contains(path) : _collapsed.Contains(path);

    /// <summary>Whether the entity at a path places a scene.</summary>
    private bool Places(string path) => (Scene?.Find(path) ?? Shown?.Find(path)) is { PlacedScene: not null };

    /// <summary>Shows an entity's children in the hierarchy, or hides them when they show.</summary>
    public void Toggle(string path)
    {
        (Places(path) ? _openedPlaced : _collapsed).SymmetricExceptWith([path]);
        Folded();
    }

    /// <summary>
    /// Selects the row this many below the selected one in the hierarchy, or above it for a negative number, stopping
    /// at the ends. With nothing selected it's the first row going down and the last going up.
    /// </summary>
    public void SelectRow(int step)
    {
        if (HierarchyRows.Step([.. Rows.Where(row => !row.Placed).Select(row => row.Path)], Selected, step) is { } path)
        {
            Select(path, reveal: true);
        }
    }

    /// <summary>
    /// Opens the selected entity in the hierarchy, as the right arrow does in a tree: its children show, and when they
    /// already do, the first of them is selected.
    /// </summary>
    public void OpenSelected()
    {
        if (Selected is not { } path || Shown?.Find(path) is not { Children.Count: > 0 })
        {
            return;
        }

        if (IsCollapsed(path))
        {
            Toggle(path);
        }
        else if (Rows.FirstOrDefault(row => !row.Placed && ScenePath.IsUnder(row.Path, path)) is { } child)
        {
            Select(child.Path, reveal: true);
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

        if (Shown?.Find(path) is { Children.Count: > 0 } && !IsCollapsed(path))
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
        if (Selected is { } path && ScenePlacement.Bounds(Placed, placed => ScenePath.IsWithin(placed.Owner, path)) is { } selected)
        {
            Camera.Frame(selected.Center, selected.Radius);
        }
        else
        {
            FrameAll();
        }
    }

    /// <summary>Points the camera at the whole scene, whatever is selected. One with nothing to show leaves it where it is.</summary>
    public void FrameAll()
    {
        if (ScenePlacement.Bounds(Placed, _ => true) is { } all)
        {
            Camera.Frame(all.Center, all.Radius);
        }
    }

    private void Folded()
    {
        Folds++;
        _rows = null;
    }

    /// <summary>Reads the open scene and every scene it places, and shows what they hold now.</summary>
    private void Load()
    {
        _files = new SceneFiles(Folder!, Name!, Scene);
        var tried = Tried;
        StopTrying();
        if (tried is not null)
        {
            Try(tried.Path, tried.Position);
        }

        if (Selected is not null && Scene?.Find(Selected) is null)
        {
            Select(null);
        }

        Revision++;
        _rows = null;
    }
}
