using SuperEditor.Commands;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor.Hierarchy;

/// <summary>
/// What the hierarchy changes in the open scene. Each change to an entity is one command, so undo takes it back and an
/// agent can do the same. Several entities are removed with one command, and copied, moved and snapped with one each. A command that's refused changes nothing, and the status bar says why. It also keeps the name that's being
/// typed for an entity.
/// </summary>
/// <param name="settings">What says how far apart the places are that an entity is snapped to. Without any, it's the usual.</param>
public sealed class HierarchyEdits(SceneSession session, ICommandRunner commands, EditorSettings? settings = null) : NameEdits
{
    /// <summary>The settings, which have the keys that the hierarchy's menus show.</summary>
    public EditorSettings Settings { get; } = settings ?? new EditorSettings();

    /// <summary>What a new entity is called until it's given a name.</summary>
    public const string NewName = "entity";

    /// <summary>What a scene made of an entity is called when nothing of the entity's name can be a file's.</summary>
    private const string NewSceneName = "scene";

    /// <summary>The scene the entity being renamed is in.</summary>
    private string? _scene;

    /// <summary>
    /// Starts typing a new name for an entity, which is selected. It has its old name to change, or nothing with
    /// <paramref name="empty"/>.
    /// </summary>
    public void Rename(string path, bool empty = false)
    {
        Leave();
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

    /// <summary>Removes entities with everything under them, as one command, so one undo brings them all back.</summary>
    public void Remove(IReadOnlyList<string> paths)
    {
        if (paths.Count > 0 && session.Name is { } scene)
        {
            commands.Run($"scene remove {CommandArguments.Written(scene)} {CommandArguments.Written(paths)}");
        }
    }

    /// <summary>Copies each of these entities to a free name beside it, and selects the copies.</summary>
    public void Duplicate(IReadOnlyList<string> paths)
    {
        var copies = new List<string>();
        foreach (string path in paths)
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
    /// Whether an entity has a position to snap: one of the scene's own with a transform, which can be the one of the
    /// scene it places.
    /// </summary>
    public bool CanSnap(string path) => session.Scene?.Find(path) is not null && session.Whole?.Scene.Find(path) is { HasTransform: true };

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
        string path = FreePath(parent, NewName);
        if (Run("scene add", path))
        {
            session.Select(path, reveal: true);
            Rename(path, empty: true);
        }
    }

    /// <summary>Places a scene at the top of the open one, on an entity that has the scene's name, and selects it.</summary>
    public void Place(string scene)
    {
        string path = FreePath(null, ScenePath.NameOf(scene));
        if (Run("scene place", scene, path))
        {
            session.Select(path, reveal: true);
        }
    }

    /// <summary>
    /// Makes a scene of its own out of an entity, called what the entity is or the next free name like that. The entity
    /// places it and stays selected.
    /// </summary>
    public void MakeScene(string path)
    {
        if (Run("scene extract", path, SceneNameFor(ScenePath.NameOf(path))))
        {
            session.Select(path);
        }
    }

    /// <summary>
    /// A free name for a scene made of an entity called this. A file's name can't have everything an entity's can, so what
    /// it can't is left out. Windows takes two names in another case for one, so any case counts as taken.
    /// </summary>
    private string SceneNameFor(string entity)
    {
        string name = string.Concat(entity.Select(letter => NewRecord.CanBeFile($"a{letter}a") ? letter : '-')).Trim('-', '.', ' ');
        name = NewRecord.CanBeFile(name) ? name : NewSceneName;
        while (session.Names.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            name = EntityNames.Free(name, [name, .. session.Names]);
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
        parent != ScenePath.ParentOf(path) && (parent is null || !ScenePath.IsWithin(parent, path));

    /// <summary>Whether any of these entities can be put under another one, or at the top for null.</summary>
    public static bool CanMove(IReadOnlyList<string> paths, string? parent) => paths.Any(path => CanMove(path, parent));

    /// <summary>
    /// Puts each of these entities that can go there under another one, or at the top for null, and selects them there.
    /// </summary>
    public void Move(IReadOnlyList<string> paths, string? parent)
    {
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

    private string FreePath(string? parent, string name)
    {
        // What's in a placed scene has its names too, and so has what's taken out of it, as that can be put back.
        var whole = session.Whole?.Scene;
        var siblings = parent is null ? whole?.Entities : whole?.Find(parent)?.Children.Concat(session.Whole!.TakenOut(parent));
        return ScenePath.Join(parent ?? "", EntityNames.Free(name, (siblings ?? []).Select(sibling => sibling.Name)));
    }
}
