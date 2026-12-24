using SuperEditor.Commands;
using SuperEditor.Scenes;

namespace SuperEditor.Hierarchy;

/// <summary>
/// What the hierarchy changes in the open scene. Each change is one command, so undo takes it back and an agent can do
/// the same. A command that's refused changes nothing, and the status bar says why. It also keeps the name that's being
/// typed for an entity.
/// </summary>
public sealed class HierarchyEdits(SceneSession session, ICommandRunner commands) : INameEdits
{
    /// <summary>What a new entity is called until it's given a name.</summary>
    public const string NewName = "entity";

    /// <summary>The scene the entity being renamed is in.</summary>
    private string? _scene;

    /// <summary>Whether the list has made the row with the field in it, which it doesn't for one far out of sight.</summary>
    private bool _shows;

    /// <summary>The path of the entity whose name is being typed, or null when none is.</summary>
    public string? Renaming { get; private set; }

    /// <summary>The name as it's typed so far.</summary>
    public string Typed { get; private set; } = "";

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

        if (session.Selected is null)
        {
            return;
        }

        _scene = session.Name;
        _shows = false;
        Renaming = path;
        Typed = empty ? "" : NameOf(path);
    }

    /// <summary>The field is there to type in.</summary>
    public void Shows() => _shows = true;

    /// <summary>Takes what the field has in it now.</summary>
    public void Type(string name) => Typed = name;

    /// <summary>Enter was pressed with this in the field. A name that's refused stays there to be changed.</summary>
    public void Enter(string name)
    {
        Type(name);
        if (Finish())
        {
            Cancel();

            // With another name it can have another place among its siblings.
            session.Select(session.Selected, reveal: true);
        }
    }

    /// <summary>The field was left, which takes the name as Enter does. One that's refused is let go.</summary>
    public void Leave()
    {
        if (Renaming is not null)
        {
            Finish();
            Cancel();
        }
    }

    /// <summary>Stops typing a name, and the entity keeps the one it has.</summary>
    public void Cancel()
    {
        Renaming = null;
        Typed = "";
    }

    /// <summary>
    /// Stops typing a name when its entity is gone, such as after its file was changed, and takes the name when another
    /// entity is selected. A field that's out of sight is scrolled to.
    /// </summary>
    public void Follow()
    {
        if (Renaming is not { } path)
        {
            return;
        }

        if (session.Name != _scene || session.Scene?.Find(path) is null)
        {
            Cancel();
        }
        else if (session.Selected != path)
        {
            Leave();
        }
        else if (!_shows)
        {
            _shows = true;
            session.Select(path, reveal: true);
        }
    }

    /// <summary>Removes an entity with everything under it.</summary>
    public void Remove(string path) => Run("scene remove", path);

    /// <summary>Copies an entity to a free name beside it, and selects the copy.</summary>
    public void Duplicate(string path)
    {
        string to = FreePath(ScenePath.ParentOf(path), NameOf(path));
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
        string path = FreePath(null, NameOf(scene));
        if (Run("scene place", scene, path))
        {
            session.Select(path, reveal: true);
        }
    }

    /// <summary>Whether putting an entity under another one, or at the top for null, would be a change that can be made.</summary>
    public static bool CanMove(string path, string? parent) =>
        parent != ScenePath.ParentOf(path) && parent != path && (parent is null || !ScenePath.IsUnder(parent, path));

    /// <summary>Puts an entity under another one, or at the top for null, and selects it there.</summary>
    public void Move(string path, string? parent)
    {
        if (CanMove(path, parent) && Run("scene move", path, parent ?? SceneMoveCommand.Top))
        {
            session.Select(ScenePath.Join(parent ?? "", NameOf(path)), reveal: true);
        }
    }

    /// <summary>Gives the entity the name that was typed, and says whether there's nothing left to do.</summary>
    private bool Finish()
    {
        string path = Renaming!;
        string name = Typed.Trim();
        if (name.Length == 0 || name == NameOf(path))
        {
            return true;
        }

        return Run("scene rename", path, name);
    }

    /// <summary>Runs a command on the open scene, with these after the scene's name, and says whether it did it.</summary>
    private bool Run(string command, params IEnumerable<string> arguments) =>
        session.Name is { } scene
        && commands.Run($"{command} {string.Join(' ', arguments.Prepend(scene).Select(CommandArguments.Written))}").Ok;

    private string FreePath(string? parent, string name)
    {
        var siblings = parent is null ? session.Scene?.Entities : session.Scene?.Find(parent)?.Children;
        return ScenePath.Join(parent ?? "", EntityNames.Free(name, (siblings ?? []).Select(sibling => sibling.Name)));
    }

    /// <summary>The last name in a path, of an entity or of a scene.</summary>
    private static string NameOf(string path) => path[(path.LastIndexOf(ScenePath.Separator) + 1)..];
}
