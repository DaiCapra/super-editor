using System.Text.Json;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// An entity of the running game that's a copy of one of the open scene's, inside another scene that places the open one.
/// </summary>
/// <param name="id">What the game's link calls it.</param>
/// <param name="written">What the scenes round it write over each of its components.</param>
public sealed class LiveCopy(string id, Func<string, IReadOnlyList<JsonElement>> written)
{
    public string Id => id;

    /// <summary>Whether a field of a component is as the open scene has it, and nothing round the copy writes another value over it.</summary>
    /// <param name="field">The way to it in the component, such as <c>falloff.fadeStart</c>.</param>
    public bool Follows(string component, string field) => !written(component).Any(over => Writes(over, field));

    private static bool Writes(JsonElement over, string field)
    {
        if (over.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        var value = SceneComponent.AsObject(over);
        foreach (string name in field.Split('.'))
        {
            if (value.ValueKind != JsonValueKind.Object)
            {
                return true;
            }

            if (!value.TryGetProperty(name, out value))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// Which entity of the scene that's open in the editor an entity of the running game is, and the other way round. The game
/// says the scene file each is from and its path there, with single slashes all the way, such as <c>torch-left/flame</c>
/// for the flame of a torch that's placed. The editor has two before what's inside a placed scene, as in
/// <c>torch-left//flame</c>.
/// </summary>
public sealed class LiveOrigins(LiveWorld world, SceneSession session)
{
    private static readonly IReadOnlyList<string> None = [];

    private readonly PlacedCopies? _files = session.Folder is { } folder ? new PlacedCopies(folder) : null;

    /// <summary>Where the open scene is inside each other scene that the game has entities of.</summary>
    private readonly Dictionary<string, CopiesInside> _inside = new(StringComparer.Ordinal);

    /// <summary>The copies by the open scene's keys.</summary>
    private readonly Dictionary<string, List<LiveCopy>> _copies = new(StringComparer.Ordinal);
    private (int Scene, int Shape) _copiesOf = (-1, -1);

    /// <summary>The open scene's keys by the path the game has for each.</summary>
    private readonly Dictionary<string, string> _keys = new(StringComparer.Ordinal);

    /// <summary>The ids of the game's entities by the open scene's keys.</summary>
    private readonly Dictionary<string, List<string>> _ids = new(StringComparer.Ordinal);
    private int _scene = -1;
    private int _shape = -1;

    /// <summary>
    /// The open scene's key for an entity of the game, such as <c>door/leaf</c> or <c>torch-left//flame</c>. Null for one
    /// the game made, one from another scene and one that the open scene's file no longer has.
    /// </summary>
    public string? KeyOf(string id)
    {
        Follow();
        return world.Entities.GetValueOrDefault(id) is { } entity ? KeyOf(entity) : null;
    }

    /// <summary>
    /// The game's entities that are the open scene's with this key. There can be several, as code can place the same scene
    /// more than once, and none, as the game may not have it now.
    /// </summary>
    public IReadOnlyList<string> IdsOf(string key)
    {
        Follow();
        return _ids.GetValueOrDefault(key) ?? None;
    }

    /// <summary>The same for what's at a path inside the scene that one of the open scene's entities places, such as <c>flame</c>.</summary>
    public IReadOnlyList<string> IdsInside(string owner, string inside)
    {
        Follow();
        return _keys.TryGetValue(ScenePath.Join(owner, inside), out string? key) ? IdsOf(key) : None;
    }

    /// <summary>
    /// The game's entities that are copies of the open scene's one with this key, inside the scenes the game has that place the
    /// open one. With a torch's prefab open that's what each torch of the crypt has there.
    /// </summary>
    public IReadOnlyList<LiveCopy> CopiesOf(string key)
    {
        if (_copiesOf.Scene != session.Revision)
        {
            _inside.Clear();
        }

        if (_copiesOf != (session.Revision, world.Shape))
        {
            _copiesOf = (session.Revision, world.Shape);
            FindCopies();
        }

        return _copies.GetValueOrDefault(key) ?? [];
    }

    /// <summary>Looks whether the scenes that place the open one changed, which nothing else tells of while they aren't open.</summary>
    public void Refresh()
    {
        if (_files?.Refresh() == true)
        {
            _inside.Clear();
            _copiesOf = (-1, -1);
        }
    }

    private void FindCopies()
    {
        _copies.Clear();
        if (_files is null || session.Whole is not { } whole)
        {
            return;
        }

        foreach (var entity in world.Entities.Values)
        {
            if (entity.Scene is not { } scene || entity.Path is not { } path || scene == session.Name)
            {
                continue;
            }

            if (!_inside.TryGetValue(scene, out var inside))
            {
                _inside.Add(scene, inside = _files.In(scene, session.Name!, whole));
            }

            if (inside.Keys.TryGetValue(path, out string? key))
            {
                if (!_copies.TryGetValue(key, out var copies))
                {
                    _copies.Add(key, copies = []);
                }

                copies.Add(new LiveCopy(entity.Id, component => inside.Written.GetValueOrDefault((path, component)) ?? []));
            }
        }
    }

    private string? KeyOf(LiveEntity entity) =>
        entity.Path is { } path && entity.Scene == session.Name ? _keys.GetValueOrDefault(path) : null;

    private void Follow()
    {
        if (_scene == session.Revision && _shape == world.Shape)
        {
            return;
        }

        if (_scene != session.Revision)
        {
            _scene = session.Revision;
            _keys.Clear();
            foreach (var entity in session.Whole?.Scene.All ?? [])
            {
                _keys.TryAdd(PathInGame(entity.Path), entity.Path);
            }
        }

        _shape = world.Shape;
        _ids.Clear();
        foreach (var entity in world.Entities.Values)
        {
            if (KeyOf(entity) is not { } key)
            {
                continue;
            }

            if (!_ids.TryGetValue(key, out var ids))
            {
                _ids.Add(key, ids = []);
            }

            ids.Add(entity.Id);
        }
    }

    /// <summary>The path that a running game has for the entity with this key.</summary>
    private static string PathInGame(string key) =>
        WholeScene.PathOf(key);
}
