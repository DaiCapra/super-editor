using SuperEditor.Commands;
using SuperEditor.Scenes;

namespace SuperEditor.Hierarchy;

/// <summary>
/// What the hierarchy changes in the open scene. Each change is one command, so undo takes it back and an agent can do
/// the same. A command that's refused changes nothing, and the status bar says why. It also keeps the name that's being
/// typed for an entity.
/// </summary>
public sealed class HierarchyEdits(SceneSession session, ICommandRunner commands) : NameEdits
{
    /// <summary>What a new entity is called until it's given a name.</summary>
    public const string NewName = "entity";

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
            session.Select(session.Selected, reveal: true);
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
            session.Select(Renaming, reveal: true);
        }
    }

    protected override bool Give(string name) => Run("scene rename", Renaming!, name);

    /// <summary>Removes an entity with everything under it.</summary>
    public void Remove(string path) => Run("scene remove", path);

    /// <summary>Copies an entity to a free name beside it, and selects the copy.</summary>
    public void Duplicate(string path)
    {
        string to = FreePath(ScenePath.ParentOf(path), ScenePath.NameOf(path));
        if (Run("scene copy", path, to))
        {
            session.Select(to, reveal: true);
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

    /// <summary>Whether putting an entity under another one, or at the top for null, would be a change that can be made.</summary>
    public static bool CanMove(string path, string? parent) =>
        parent != ScenePath.ParentOf(path) && (parent is null || !ScenePath.IsWithin(parent, path));

    /// <summary>Puts an entity under another one, or at the top for null, and selects it there.</summary>
    public void Move(string path, string? parent)
    {
        if (CanMove(path, parent) && Run("scene move", path, parent ?? SceneCommands.Top))
        {
            session.Select(ScenePath.Join(parent ?? "", ScenePath.NameOf(path)), reveal: true);
        }
    }

    /// <summary>Runs a command on the open scene, with these after the scene's name, and says whether it did it.</summary>
    private bool Run(string command, params IEnumerable<string> arguments) =>
        session.Name is { } scene
        && commands.Run($"{command} {string.Join(' ', arguments.Prepend(scene).Select(CommandArguments.Written))}").Ok;

    private string FreePath(string? parent, string name)
    {
        // What's in a placed scene has its names too.
        var whole = session.Whole?.Scene;
        var siblings = parent is null ? whole?.Entities : whole?.Find(parent)?.Children;
        return ScenePath.Join(parent ?? "", EntityNames.Free(name, (siblings ?? []).Select(sibling => sibling.Name)));
    }
}
