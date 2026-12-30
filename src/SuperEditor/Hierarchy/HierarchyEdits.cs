using System.Numerics;
using SuperEditor.Browser;
using SuperEditor.Commands;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor.Hierarchy;

/// <summary>
/// What the hierarchy changes in the open scene. Each change to an entity is one command, so undo takes it back and an
/// agent can do the same. Several entities are removed with one command, and copied, moved and snapped with one each.
/// A command that's refused changes nothing, and the log says why. It also keeps the name that's being typed for an
/// entity.
/// </summary>
/// <param name="settings">What says how far apart the places are that an entity is snapped to. Without any, it's the usual.</param>
public sealed class HierarchyEdits(SceneSession session, ICommandRunner commands, EditorSettings? settings = null) : NameEdits
{
    /// <summary>The settings, which have the keys that the hierarchy's menus show.</summary>
    public EditorSettings Settings { get; } = settings ?? new EditorSettings();

    /// <summary>What a new entity is called until it's given a name.</summary>
    public const string NewName = "entity";

    /// <summary>What a prefab made of an entity is called when nothing of the entity's name can be a file's.</summary>
    private const string NewPrefabName = "prefab";

    /// <summary>The scene the entity being renamed is in.</summary>
    private string? _scene;

    /// <summary>
    /// Starts typing a new name for an entity, which is selected. It has its old name to change, or nothing with
    /// <paramref name="empty"/>.
    /// </summary>
    public void Rename(string path, bool empty = false)
    {
        Leave();
        if (IsInside(path))
        {
            return;
        }

        if (session.Selected != path)
        {
            session.Select(path);
        }

        if (session.Selected is not null)
        {
            _scene = session.Name;
            Begin(path, ScenePath.NameOf(path), empty);
        }
    }

    public override void Enter(string name)
    {
        base.Enter(name);
        if (Renaming is null)
        {
            // With another name it can have another place among its siblings.
            session.RevealSelected();
        }
    }

    /// <summary>The same as for any name, and a field that's out of sight is scrolled to.</summary>
    protected override void Follow()
    {
        if (session.Name != _scene || session.Scene?.Find(Renaming!) is null)
        {
            Cancel();
        }
        else if (session.Selected != Renaming)
        {
            Leave();
        }
        else if (!Shows)
        {
            Shows = true;
            session.RevealSelected();
        }
    }

    protected override bool Give(string name) => Run("scene rename", Renaming!, name);

    /// <summary>
    /// What something done to an entity is done to: every selected one when it's one of several, and else it alone. Of
    /// the selected ones it's those that aren't under another, as each takes what's under it along.
    /// </summary>
    public IReadOnlyList<string> With(string path) => session.Selection.Count > 1 && session.IsSelected(path) ? session.SelectedTops : [path];

    /// <summary>
    /// Removes entities with everything under them, as one command, so one undo brings them all back. One inside a placed
    /// scene is taken out of that place, with a command each.
    /// </summary>
    public void Remove(IReadOnlyList<string> paths)
    {
        string[] own = [.. paths.Where(path => !IsInside(path))];
        if (own.Length > 0 && session.Name is { } scene)
        {
            commands.Run($"scene remove {CommandArguments.Written(scene)} {CommandArguments.Written(own)}");
        }

        foreach (string path in paths.Where(IsInside))
        {
            TakeOut(WholeScene.OwnerOf(path), WholeScene.PathInside(path)!);
        }
    }

    /// <summary>Whether a path is the key of an entity inside a placed scene, whose place in the tree is that scene's own.</summary>
    private static bool IsInside(string path) => WholeScene.OwnerOf(path) != path;

    /// <summary>Copies each of these entities to a free name beside it, and selects the copies.</summary>
    public void Duplicate(IReadOnlyList<string> paths)
    {
        var copies = new List<string>();
        foreach (string path in paths.Where(path => !IsInside(path)))
        {
            string to = FreePath(ScenePath.ParentOf(path), ScenePath.NameOf(path));
            if (Run("scene copy", path, to))
            {
                copies.Add(to);
            }
        }

        session.SelectSeveral(copies, reveal: true);
    }

    /// <summary>
    /// Whether an entity has a position to snap: one with a transform, which can be the one of the scene it places.
    /// </summary>
    public bool CanSnap(string path) => session.Whole?.Scene.Find(path) is { HasTransform: true };

    /// <summary>
    /// Puts an entity at the nearest place of the snap grid, on all three axes, and takes everything under it along.
    /// One that's there already is left alone, with no command.
    /// </summary>
    public void Snap(string path)
    {
        if (!CanSnap(path) || session.Name is not { } scene)
        {
            return;
        }

        var position = SceneTransform.Values(session.Whole!.Scene.Find(path)!)!.Value.Position;
        var snapped = SnapGrid.Nearest(position, SnapGrid.StepOf(Settings));
        if (snapped != position)
        {
            string value = $"{SceneTransform.Component}.{SceneTransform.Position}";
            commands.Run(SceneValue.Command(scene, path, value, SceneTransform.Json(snapped)));
        }
    }

    /// <summary>Snaps each of these entities that has a position to snap.</summary>
    public void Snap(IReadOnlyList<string> paths)
    {
        foreach (string path in paths)
        {
            Snap(path);
        }
    }

    /// <summary>Gives the selected entity's camera the view that the scene view has.</summary>
    public void AimCamera()
    {
        if (CameraAim.Command(session) is { } command)
        {
            commands.Run(command);
        }
    }

    /// <summary>Adds an entity under another one, or at the top for null, and starts typing its name.</summary>
    public void Add(string? parent)
    {
        string path = FreePath(parent ?? Top, NewName);

        // A search would hide the new entity, and the field for its name with it.
        session.Search("");
        if (Run("scene add", path))
        {
            session.Select(path, reveal: true);
            Rename(path, empty: true);
        }
    }

    /// <summary>What the open prefab has at its top, which everything in it goes under, or null in a scene.</summary>
    private string? Top => session.Name is { } name && SceneNames.IsPrefab(name) ? session.Scene?.Entities.FirstOrDefault()?.Path : null;

    /// <summary>
    /// Places a scene or a prefab in the open one, on an entity that has its name, and selects it. It goes under an entity,
    /// or at the top for null, and stands at a point of the world or else at its parent.
    /// </summary>
    public void Place(string placed, string? parent = null, Vector3? point = null)
    {
        parent ??= Top;
        string path = FreePath(parent, ScenePath.NameOf(SceneNames.Plain(placed)));
        bool done = point is { } at && FromParent(parent, at) is { } position
            ? Adds(path, $$"""{ {{SceneNames.Placing(placed)}}, "{{SceneTransform.Component}}": { "{{SceneTransform.Position}}": {{SceneTransform.Json(position)}} } }""")
            : Run("scene place", placed, path);
        if (done)
        {
            session.Search("");
            session.Select(path, reveal: true);
        }
    }

    /// <summary>The same for a file that's dragged here.</summary>
    public void Place(CarriedFile file, string? parent = null, Vector3? point = null)
    {
        if (ContentFiles.SceneIn(file.Path) is { } placed)
        {
            Place(placed, parent, point);
        }
    }

    /// <summary>Whether a scene or a prefab can go in the open one, which can't be itself, and only a prefab goes in a prefab.</summary>
    public bool CanPlace(string placed) =>
        session is { Name: { } open, Scene: not null } && placed != open && (SceneNames.IsPrefab(placed) || !SceneNames.IsPrefab(open));

    /// <summary>The same for a file that's dragged here, which can be of any kind.</summary>
    public bool CanPlace(CarriedFile file) => ContentFiles.SceneIn(file.Path) is { } placed && CanPlace(placed);

    /// <summary>A point of the world counted from an entity, or null when that's squashed flat.</summary>
    private Vector3? FromParent(string? parent, Vector3 point)
    {
        var world = parent is null ? Matrix4x4.Identity : ScenePlacement.Find(session.Placed, parent)?.World ?? Matrix4x4.Identity;
        if (!Matrix4x4.Invert(world, out var inverse))
        {
            return null;
        }

        var from = Vector3.Transform(point, inverse);
        return new Vector3(SnapGrid.Rounded(from.X), SnapGrid.Rounded(from.Y), SnapGrid.Rounded(from.Z));
    }

    /// <summary>
    /// Makes a prefab of an entity, called what the entity is or the next free name like that. The entity places it and
    /// stays selected.
    /// </summary>
    public void MakePrefab(string path)
    {
        if (Run("scene extract", path, SceneNames.Prefab(PrefabNameFor(ScenePath.NameOf(path)))))
        {
            session.Select(path);
        }
    }

    /// <summary>Selects every entity of the open scene that places this.</summary>
    public void SelectCopies(string placed) =>
        session.SelectSeveral([.. (session.Scene?.All ?? []).Where(entity => entity.PlacedScene == placed).Select(entity => entity.Path)]);

    /// <summary>Moves all that an entity changes of what it places into the file of that, for every place of it.</summary>
    public void Apply(string path) => Run("scene apply", path);

    /// <summary>Takes back all that entities change of what they place.</summary>
    public void Revert(IReadOnlyList<string> paths) => RunOn("scene revert", paths);

    /// <summary>Makes what an entity places the open scene's own.</summary>
    public void Unpack(string path) => Run("scene unpack", path);

    /// <summary>Has an entity place something else where it stands.</summary>
    public void Replace(string path, string placed) => Run("scene replace", path, placed);

    /// <summary>
    /// A free name for a prefab made of an entity called this. A file's name can't have everything an entity's can, so what
    /// it can't is left out. Windows takes two names in another case for one, so any case counts as taken.
    /// </summary>
    private string PrefabNameFor(string entity)
    {
        string name = string.Concat(entity.Select(letter => NewRecord.CanBeFile($"a{letter}a") ? letter : '-')).Trim('-', '.', ' ');
        name = NewRecord.CanBeFile(name) ? name : NewPrefabName;
        string[] prefabs = [.. session.Names.Where(SceneNames.IsPrefab).Select(SceneNames.Plain)];
        while (prefabs.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            name = EntityNames.Free(name, [name, .. prefabs]);
        }

        return name;
    }

    /// <summary>The scene that an entity of the open one places and that can be opened, or null when there's none.</summary>
    public string? OpensOn(string path) => session.Scene?.Find(path)?.PlacedScene is { } placed && session.Names.Contains(placed) ? placed : null;

    /// <summary>
    /// Takes an entity or a component out of the scene that an entity places, there only, and selects the entity that
    /// places it, whose properties list what's taken out.
    /// </summary>
    /// <param name="path">Its path from that entity, such as <c>flame</c> or <c>flame/pointLight</c>.</param>
    public void TakeOut(string owner, string path)
    {
        if (Run("scene take-out", owner, path))
        {
            session.Select(owner);
        }
    }

    /// <summary>Puts back what <see cref="TakeOut"/> took out, as the placed scene has it.</summary>
    public void PutBack(string owner, string path)
    {
        if (session.Name is { } scene && commands.Run(SceneValue.Command(scene, owner, path, null)).Ok)
        {
            session.Select(owner);
        }
    }

    /// <summary>Whether putting an entity under another one, or at the top for null, would be a change that can be made.</summary>
    public static bool CanMove(string path, string? parent) =>
        !IsInside(path) && parent != ScenePath.ParentOf(path) && (parent is null || !ScenePath.IsWithin(parent, path));

    /// <summary>Whether any of these entities can be put under another one, or at the top for null.</summary>
    public static bool CanMove(IReadOnlyList<string> paths, string? parent) => paths.Any(path => CanMove(path, parent));

    /// <summary>Whether any of these entities can go to the top of the open scene. A prefab has one entity there, so that's under it.</summary>
    public bool CanMoveToTop(IReadOnlyList<string> paths) => CanMove(paths, Top);

    /// <summary>
    /// Puts each of these entities that can go there under another one, or at the top for null, and selects them there.
    /// </summary>
    public void Move(IReadOnlyList<string> paths, string? parent)
    {
        parent ??= Top;
        var moved = new List<string>();
        foreach (string path in paths)
        {
            if (CanMove(path, parent) && Run("scene move", path, parent ?? SceneCommands.Top))
            {
                moved.Add(ScenePath.Join(parent ?? "", ScenePath.NameOf(path)));
            }
        }

        session.SelectSeveral(moved, reveal: true);
    }

    /// <summary>Runs a command on the open scene, with these after the scene's name, and says whether it did it.</summary>
    private bool Run(string command, params IEnumerable<string> arguments) =>
        session.Name is { } scene
        && commands.Run($"{command} {string.Join(' ', arguments.Prepend(scene).Select(CommandArguments.Written))}").Ok;

    /// <summary>Adds an entity with these components.</summary>
    private bool Adds(string path, string json) =>
        session.Name is { } scene && commands.Run($"scene add {CommandArguments.Written(scene)} {CommandArguments.Written(path)} {json}").Ok;

    /// <summary>The same for a command that takes several entities at once.</summary>
    private void RunOn(string command, IReadOnlyList<string> paths)
    {
        if (session.Name is { } scene)
        {
            commands.Run($"{command} {CommandArguments.Written(scene)} {CommandArguments.Written(paths)}");
        }
    }

    private string FreePath(string? parent, string name)
    {
        // What's in a placed scene has its names too, and so has what's taken out of it, as that can be put back.
        var whole = session.Whole?.Scene;
        var siblings = parent is null ? whole?.Entities : whole?.Find(parent)?.Children.Concat(session.Whole!.TakenOut(parent));
        return ScenePath.Join(parent ?? "", EntityNames.Free(name, (siblings ?? []).Select(sibling => sibling.Name)));
    }
}
