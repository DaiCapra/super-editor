using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// Which entity of the scene that's open in the editor an entity of the running game is, and the other way round. The game
/// says the scene file each is from and its path there, with single slashes all the way, such as <c>torch-left/flame</c>
/// for the flame of a torch that's placed. The editor has two before what's inside a placed scene, as in
/// <c>torch-left//flame</c>.
/// </summary>
public sealed class LiveOrigins(LiveWorld world, SceneSession session)
{
    private static readonly IReadOnlyList<string> None = [];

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
        WholeScene.PathInside(key) is { } inside ? ScenePath.Join(WholeScene.OwnerOf(key), inside) : key;
}
