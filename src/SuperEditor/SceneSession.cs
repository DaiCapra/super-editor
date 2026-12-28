using System.Numerics;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;
using SuperEditor.Scenes;
using SuperEditor.SceneView;

namespace SuperEditor;

/// <summary>
/// The scenes the editor has open, each a tab, and the one of them that shows: what its file holds, where everything in
/// it stands, what's selected, how the hierarchy is folded and where the scene view looks from. The others keep what was
/// selected and folded in them and where the camera was. The files are the only state of the scene itself, so
/// <see cref="Refresh"/> reads them again when they change on disk.
/// </summary>
public sealed class SceneSession
{
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);

    /// <summary>The entities that place a scene and show what's in it. They start closed, as a level can place hundreds.</summary>
    private readonly HashSet<string> _openedPlaced = new(StringComparer.Ordinal);
    private IReadOnlyList<HierarchyRow>? _rows;
    private IReadOnlyList<string>? _tops;

    /// <summary>Every selected entity's path, for asking whether one is among them.</summary>
    private readonly HashSet<string> _picked = new(StringComparer.Ordinal);

    /// <summary>The entity a click with Shift selects from: the last one that was picked by itself or added.</summary>
    private string? _anchor;

    /// <summary>How the open scenes that don't show were left, by their names.</summary>
    private readonly Dictionary<string, LeftScene> _left = new(StringComparer.Ordinal);

    /// <summary>What the open scene's files last held, or null when none is open.</summary>
    private SceneFiles? _files;

    /// <summary>Where everything stands as the files have it, whatever is being tried.</summary>
    private IReadOnlyList<PlacedEntity> _laidOut = [];

    /// <summary>The boxes round the models that are known, by the models' names.</summary>
    private IReadOnlyDictionary<string, ModelBox> _boxes = new Dictionary<string, ModelBox>();

    /// <summary>
    /// How the camera stood once it was put on all of a scene that was just opened, or null once that has been done for
    /// the models as big as they really are.
    /// </summary>
    private CameraPlace? _opened;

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

    /// <summary>
    /// The names of the scenes that are open, in the order they were opened, with <see cref="Name"/> among them. It's a new
    /// list whenever it changes.
    /// </summary>
    public IReadOnlyList<string> Tabs { get; private set; } = [];

    /// <summary>The name of the open scene that shows, such as <c>crypt</c>, or null when none is open.</summary>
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
    /// The transforms being tried on entities, by their paths, such as while one is dragged, or null when none is. They're
    /// counted from the entities' parents as a file would have them. <see cref="Placed"/> shows them, and
    /// <see cref="Scene"/> and the files don't have them.
    /// </summary>
    public IReadOnlyDictionary<string, TransformValues>? Tried { get; private set; }

    /// <summary>What's wrong with the files that were read, each as <c>file:line: problem</c>.</summary>
    public IReadOnlyList<string> Problems => _files?.Problems ?? [];

    /// <summary>Rises each time the files are read, so what shows the scene knows to look again.</summary>
    public int Revision { get; private set; }

    /// <summary>Rises each time an entity's children are shown or hidden in the hierarchy.</summary>
    public int Folds { get; private set; }

    /// <summary>
    /// The path of the selected entity, or null when nothing is selected. With several selected it's the one that was
    /// picked last, which the properties and the move handle are of.
    /// </summary>
    public string? Selected { get; private set; }

    /// <summary>
    /// The path of every selected entity, in the order they were picked, with <see cref="Selected"/> among them. It's a
    /// new list whenever it changes.
    /// </summary>
    public IReadOnlyList<string> Selection { get; private set; } = [];

    /// <summary>
    /// The selected entities that aren't under another selected one, in the order the scene has them. What's done to
    /// these is done to everything selected, as each takes what's under it along.
    /// </summary>
    public IReadOnlyList<string> SelectedTops => _tops ??=
    [
        .. (Scene?.All ?? []).Select(entity => entity.Path).Where(path => _picked.Contains(path) && !Ancestors(path).Any(_picked.Contains)),
    ];

    /// <summary>Whether the entity at a path is one of the selected ones.</summary>
    public bool IsSelected(string path) => _picked.Contains(path);

    /// <summary>Whether the entity at a path is one of the selected ones or under one of them.</summary>
    public bool IsWithinSelection(string path)
    {
        // Asked of everything in the scene for every frame, so it makes nothing but the parents' paths.
        for (string? at = path; at is not null && _picked.Count > 0; at = ScenePath.ParentOf(at))
        {
            if (_picked.Contains(at))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> Ancestors(string path)
    {
        for (string? above = ScenePath.ParentOf(path); above is not null; above = ScenePath.ParentOf(above))
        {
            yield return above;
        }
    }

    /// <summary>The selected entity when it was selected somewhere other than the hierarchy, which then scrolls to it.</summary>
    public string? Revealed { get; private set; }

    /// <summary>Rises each time an entity is revealed, so revealing the same one twice scrolls to it twice.</summary>
    public int Reveals { get; private set; }

    /// <summary>Where the scene view looks from. It's kept here so it outlives the view's picture.</summary>
    public SceneCamera Camera { get; } = new();

    /// <summary>The hierarchy's rows, as the scene and the folding stand.</summary>
    public IReadOnlyList<HierarchyRow> Rows => _rows ??= Scene is null ? [] : HierarchyRows.Of(Shown!, IsCollapsed, Scene, Whole is { } whole ? whole.TakenOut : null);

    /// <summary>The scene with what it places laid out in it, which is what the hierarchy lists, or the file alone.</summary>
    private Scene? Shown => Whole?.Scene ?? Scene;

    /// <summary>Told when something is selected here, or nothing is, by whoever does it. The properties and the keys follow.</summary>
    public Action<bool>? Chosen { get; set; }

    /// <summary>
    /// Shows a scene of the folder by name. One that's open already is as it was left, and any other opens in a tab of its
    /// own, with nothing selected and the camera on all of it. The one that shows stays as it is.
    /// </summary>
    public void Open(string name)
    {
        if (Folder is null)
        {
            throw new InvalidOperationException("A scene can only be opened from a folder of scenes.");
        }

        if (name == Name)
        {
            Refresh();
            return;
        }

        if (Name is { } last)
        {
            if (Names.Contains(last))
            {
                _left[last] = new LeftScene(Selection, Selected, _anchor, [.. _collapsed], [.. _openedPlaced], Camera.Kept, _opened);
            }
            else
            {
                // Its file is gone, so there's nothing to go back to.
                Tabs = [.. Tabs.Where(tab => tab != last)];
            }
        }

        Show(name);
    }

    /// <summary>
    /// Closes the tab of an open scene. When it's the one that shows, the next one does then, or the one before the last.
    /// After the only one, no scene is open. It's false when the scene had no tab.
    /// </summary>
    public bool Close(string name)
    {
        int at = Tabs.ToList().IndexOf(name);
        if (at < 0)
        {
            return false;
        }

        Tabs = [.. Tabs.Where(tab => tab != name)];
        _left.Remove(name);
        if (name == Name && Tabs.Count > 0)
        {
            Show(Tabs[Math.Min(at, Tabs.Count - 1)]);
        }
        else if (name == Name)
        {
            ShowNothing();
        }

        return true;
    }

    /// <summary>Shows the open scene this many tabs after the one that shows, or before it for a negative number, round from the last to the first.</summary>
    public void StepTab(int by)
    {
        if (Name is { } name && Tabs.Count > 1)
        {
            int at = Tabs.ToList().IndexOf(name);
            Open(Tabs[((at + by) % Tabs.Count + Tabs.Count) % Tabs.Count]);
        }
    }

    /// <summary>Has an open scene go on under another name, as its file has that now. Nothing else about it changes.</summary>
    public void Rename(string from, string to)
    {
        if (!Tabs.Contains(from))
        {
            return;
        }

        Tabs = [.. Tabs.Select(tab => tab == from ? to : tab)];
        if (_left.Remove(from, out var left))
        {
            _left[to] = left;
        }

        if (Name == from)
        {
            Name = to;
            Load();
        }
    }

    /// <summary>Shows a scene as it was left, or as one that was just opened, and leaves the last one behind.</summary>
    private void Show(string name)
    {
        StopTrying();
        SetSelection([], null, null);
        if (!Tabs.Contains(name))
        {
            Tabs = [.. Tabs, name];
        }

        Name = name;
        _files = null;
        _collapsed.Clear();
        _openedPlaced.Clear();
        bool wasOpen = _left.Remove(name, out var left);
        if (wasOpen)
        {
            _collapsed.UnionWith(left!.Collapsed);
            _openedPlaced.UnionWith(left.OpenedPlaced);
            SetSelection(left.Selection, left.Selected, left.Anchor);
        }

        Folded();
        Load();
        if (wasOpen)
        {
            Camera.Restore(left!.Camera);
            _opened = left.Opened;
        }
        else
        {
            _opened = Camera.Kept;
            FrameAll();
        }

        Chosen?.Invoke(Selected is not null);
    }

    /// <summary>Has no scene open, and so nothing selected or shown.</summary>
    private void ShowNothing()
    {
        SetSelection([], null, null);
        Name = null;
        _files = null;
        _opened = null;
        _collapsed.Clear();
        _openedPlaced.Clear();
        Folded();
        StopTrying();
        LayOut();
        Revision++;
        _tops = null;
        Chosen?.Invoke(false);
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

        if (moved is not null && moved.Scene == Name)
        {
            string? Now(string? path) => path is null ? null : moved.Moved(path) ?? path;
            SetSelection([.. Selection.Select(path => Now(path)!)], Now(Selected), Now(_anchor));
            foreach (var folds in new[] { _collapsed, _openedPlaced })
            {
                string[] paths = [.. folds.Select(path => moved.Moved(path) ?? path)];
                folds.Clear();
                folds.UnionWith(paths);
            }
        }
        else if (moved is not null && _left.TryGetValue(moved.Scene, out var left))
        {
            _left[moved.Scene] = left.With(moved);
        }

        Load();
    }

    /// <summary>
    /// Shows entities with other transforms, by their paths, with everything under them moved along, until something else
    /// is tried or <see cref="StopTrying"/>. No file is touched, and reading the files again in between doesn't end it. A
    /// path where the scene has no entity with a transform is left out. It's false, and nothing is tried, when that leaves none.
    /// </summary>
    public bool Try(IReadOnlyDictionary<string, TransformValues> transforms)
    {
        var tried = transforms.Where(one => ValuesOf(one.Key) is not null).ToDictionary(StringComparer.Ordinal);
        if (tried.Count == 0)
        {
            StopTrying();
            return false;
        }

        if (Tried is null || Tried.Count != tried.Count || tried.Any(one => !Tried.TryGetValue(one.Key, out var last) || last != one.Value))
        {
            Tried = tried;
            Placed = ScenePlacement.Moved(_laidOut, tried);
        }

        return true;
    }

    /// <summary>Tries one entity at another position, with the rotation and the scale it has.</summary>
    public bool Try(string path, Vector3 position) => Try(path, SceneTransform.Position, position);

    /// <summary>Tries one entity with another value of its transform, by the name that has in the file, and with the rest as it is.</summary>
    public bool Try(string path, string name, Vector3 value) =>
        Try(ValuesOf(path) is { } values ? new Dictionary<string, TransformValues> { [path] = values.With(name, value) } : []);

    /// <summary>The transform an entity has by the files, whether its own or from the scene it places, or null when it has none.</summary>
    private TransformValues? ValuesOf(string path) => Whole?.Scene.Find(path) is { } entity ? SceneTransform.Values(entity) : null;

    /// <summary>Shows everything where the files have it again.</summary>
    public void StopTrying()
    {
        Tried = null;
        Placed = _laidOut;
    }

    /// <summary>
    /// Takes over how big the models are, by their names, for what's clicked, outlined and framed. A model that isn't
    /// among them has a box one unit wide in its place.
    /// </summary>
    public void Measure(IReadOnlyDictionary<string, ModelBox> boxes)
    {
        _boxes = boxes;
        LayOut();
    }

    /// <summary>
    /// Says that every model of the scene that can be measured is. A scene that was just opened is framed again then, as
    /// it was framed by the boxes that stood in for them. It's left alone when someone has moved the camera since.
    /// </summary>
    public void Measured()
    {
        if (_opened is { } opened)
        {
            _opened = null;
            if (opened == Camera.Kept)
            {
                FrameAll();
            }
        }
    }

    /// <summary>Works out where everything stands from the files again, with what's tried still tried.</summary>
    private void LayOut()
    {
        _laidOut = ScenePlacement.Sized(_files?.Placed ?? [], _boxes);
        var tried = Tried;
        StopTrying();
        if (tried is not null)
        {
            Try(tried);
        }
    }

    /// <summary>
    /// Looks for scenes added to the folder or taken from it. The first scene of a project that had none is opened,
    /// as it would have been had it been there from the start. When the project had scenes and all were closed, none is.
    /// </summary>
    public void RefreshNames()
    {
        if (Folder?.Names() is not { } names || names.SequenceEqual(Names))
        {
            return;
        }

        bool hadNone = Names.Count == 0;
        Names = names;
        if (Tabs.Any(IsGone))
        {
            foreach (string gone in Tabs.Where(IsGone))
            {
                _left.Remove(gone);
            }

            Tabs = [.. Tabs.Where(tab => !IsGone(tab))];
        }

        if (Name is null && hadNone && First(names) is { } first)
        {
            Open(first);
        }

        // The one that shows stays, as its file may only be away for a moment.
        bool IsGone(string tab) => tab != Name && !names.Contains(tab);
    }

    /// <summary>
    /// Selects the entity at a path, or nothing for null or a path the scene doesn't have. With
    /// <paramref name="reveal"/>, the hierarchy opens its parents and scrolls to it.
    /// </summary>
    public void Select(string? path, bool reveal = false)
    {
        string? found = path is not null && Scene?.Find(path) is not null ? path : null;
        PickAs(found is null ? [] : [found], found, found, reveal);
    }

    /// <summary>
    /// Selects these entities, leaving out the paths the scene doesn't have. The last of them is the selected one. None
    /// leaves the selection as it is.
    /// </summary>
    public void SelectSeveral(IReadOnlyList<string> paths, bool reveal = false)
    {
        string[] found = [.. paths.Where(path => Scene?.Find(path) is not null).Distinct()];
        if (found.Length > 0)
        {
            PickAs(found, found[^1], found[^1], reveal);
        }
    }

    /// <summary>
    /// Adds an entity to the selected ones, or takes it out when it's one of them, as a click with Ctrl does. A path the
    /// scene doesn't have changes nothing.
    /// </summary>
    public void Pick(string path, bool reveal = false)
    {
        if (Scene?.Find(path) is null)
        {
            return;
        }

        if (_picked.Contains(path))
        {
            string[] left = [.. Selection.Where(picked => picked != path)];
            string? selected = Selected == path ? left.LastOrDefault() : Selected;
            PickAs(left, selected, selected);
        }
        else
        {
            PickAs([.. Selection, path], path, path, reveal);
        }
    }

    /// <summary>
    /// Selects every row of the hierarchy from the one a click with Shift goes from to this one, which is then the
    /// selected one. With nothing to go from, or with that folded away, it's this one alone.
    /// </summary>
    public void SelectTo(string path, bool reveal = false)
    {
        string[] rows = OwnRows();
        int from = Array.IndexOf(rows, _anchor ?? Selected);
        int to = Array.IndexOf(rows, path);
        if (from < 0 || to < 0)
        {
            Select(path, reveal);
            return;
        }

        PickAs(rows[Math.Min(from, to)..(Math.Max(from, to) + 1)], path, _anchor ?? Selected, reveal);
    }

    /// <summary>
    /// Selects every entity the hierarchy shows a row for. What's folded away is under one of them, so it's outlined and
    /// goes where that one goes.
    /// </summary>
    public void SelectAll()
    {
        string[] rows = OwnRows();
        if (rows.Length > 0)
        {
            PickAs(rows, Selected is { } selected && rows.Contains(selected) ? selected : rows[0], _anchor);
        }
    }

    /// <summary>Has the hierarchy open the selected entity's parents and scroll to it, with the selection as it is.</summary>
    public void RevealSelected()
    {
        Reveal(true);
        Chosen?.Invoke(Selected is not null);
    }

    /// <summary>The paths of the rows that are the scene's own, from the top down.</summary>
    private string[] OwnRows() => [.. Rows.Where(row => !row.Placed).Select(row => row.Path)];

    /// <summary>The same as <see cref="SetSelection"/>, for a selection that someone makes.</summary>
    private void PickAs(IReadOnlyList<string> paths, string? selected, string? anchor, bool reveal = false)
    {
        SetSelection(paths, selected, anchor, reveal);
        Chosen?.Invoke(selected is not null);
    }

    /// <summary>
    /// Makes these the selected entities, with one of them the one that was picked last and one the one that a click
    /// with Shift goes from. With <paramref name="reveal"/>, the hierarchy shows where the selected one is.
    /// </summary>
    private void SetSelection(IReadOnlyList<string> paths, string? selected, string? anchor, bool reveal = false)
    {
        Selected = selected;
        _anchor = anchor;
        if (!paths.SequenceEqual(Selection))
        {
            Selection = [.. paths];
            _picked.Clear();
            _picked.UnionWith(paths);
            _tops = null;
        }

        Reveal(reveal);
    }

    /// <summary>Has the hierarchy open the selected entity's parents and scroll to it, or leave its rows where they are.</summary>
    private void Reveal(bool reveal)
    {
        Revealed = reveal ? Selected : null;
        if (Revealed is { } revealed)
        {
            Reveals++;
            int opened = _collapsed.RemoveWhere(folded => ScenePath.IsUnder(revealed, folded));
            foreach (string above in Ancestors(revealed))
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
    /// Selects an entity of the scene in a file, such as <c>content/scenes/crypt.scene</c>, and opens that scene when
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

    /// <summary>Whether the hierarchy has anything to show under an entity: its children, or what's taken out from under it.</summary>
    private bool HasRowsUnder(string path) => Shown?.Find(path) is { Children.Count: > 0 } || Whole?.TakenOut(path).Count > 0;

    /// <summary>Shows an entity's children in the hierarchy, or hides them when they show.</summary>
    public void Toggle(string path)
    {
        (Places(path) ? _openedPlaced : _collapsed).SymmetricExceptWith([path]);
        Folded();
    }

    /// <summary>
    /// Selects the row this many below the selected one in the hierarchy, or above it for a negative number, stopping
    /// at the ends. With nothing selected it's the first row going down and the last going up. With
    /// <paramref name="extend"/> everything from where a click with Shift goes from to that row is selected.
    /// </summary>
    public void SelectRow(int step, bool extend = false)
    {
        if (HierarchyRows.Step(OwnRows(), Selected, step) is not { } path)
        {
            return;
        }

        if (extend)
        {
            SelectTo(path, reveal: true);
        }
        else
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
        if (Selected is not { } path || !HasRowsUnder(path))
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

        if (HasRowsUnder(path) && !IsCollapsed(path))
        {
            Toggle(path);
        }
        else if (ScenePath.ParentOf(path) is { } parent)
        {
            Select(parent, reveal: true);
        }
    }

    /// <summary>
    /// Points the camera at the selected entities and everything under them, from far enough to see all of it. With nothing
    /// selected, or a selection that has nothing to show, it's the whole scene.
    /// </summary>
    public void FrameSelection()
    {
        if (ScenePlacement.Bounds(Placed, placed => IsWithinSelection(placed.Owner)) is { } selected)
        {
            Camera.Frame(selected.Center, selected.Radius);
        }
        else
        {
            FrameAll();
        }
    }

    /// <summary>
    /// Points the camera at one entity and everything under it, which may be inside a placed scene, such as
    /// <c>torch//flame</c>. For one that has nothing to show it's what's selected.
    /// </summary>
    public void Frame(string key)
    {
        if (ScenePlacement.Bounds(Placed, placed => placed.Key == key || placed.Key.StartsWith(key + ScenePath.Separator, StringComparison.Ordinal)) is { } found)
        {
            Camera.Frame(found.Center, found.Radius);
        }
        else
        {
            FrameSelection();
        }
    }

    /// <summary>Points the camera at the whole scene, whatever is selected. One with nothing to show leaves it where it is.</summary>
    public void FrameAll()
    {
        if (ScenePlacement.Bounds(Placed, _ => true) is { } all)
        {
            Camera.Frame(all.Center, all.Radius);
        }

        if (_opened is not null)
        {
            _opened = Camera.Kept;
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
        LayOut();
        if (Selection.Any(path => Scene?.Find(path) is null))
        {
            // What's left stays selected, and the last of it is the selected one when that one is gone.
            string[] left = [.. Selection.Where(path => Scene?.Find(path) is not null)];
            string? selected = left.Contains(Selected) ? Selected : left.LastOrDefault();
            SetSelection(left, selected, left.Contains(_anchor) ? _anchor : selected);
        }

        Revision++;
        _rows = null;
        _tops = null;
    }

    /// <summary>An open scene that doesn't show, as it was left.</summary>
    /// <param name="Opened">What <see cref="_opened"/> was, for a scene that was left before its models were measured.</param>
    private sealed record LeftScene(
        IReadOnlyList<string> Selection, string? Selected, string? Anchor, IReadOnlyList<string> Collapsed, IReadOnlyList<string> OpenedPlaced, CameraPlace Camera, CameraPlace? Opened)
    {
        /// <summary>The same with an entity's paths as they are after it moved.</summary>
        public LeftScene With(EntityMove moved)
        {
            return this with { Selection = Now(Selection), Selected = NowAt(Selected), Anchor = NowAt(Anchor), Collapsed = Now(Collapsed), OpenedPlaced = Now(OpenedPlaced) };

            string? NowAt(string? path) => path is null ? null : moved.Moved(path) ?? path;
            IReadOnlyList<string> Now(IReadOnlyList<string> paths) => [.. paths.Select(path => moved.Moved(path) ?? path)];
        }
    }
}
