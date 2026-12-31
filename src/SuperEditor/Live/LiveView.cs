using SuperEditor.Hierarchy;

namespace SuperEditor.Live;

/// <summary>One of the entities that only the running game has, as a row of the hierarchy.</summary>
/// <param name="Id">The entity's id.</param>
/// <param name="Depth">How deep it is, counted from the first of its parents that's one of these too.</param>
public sealed record LiveRow(string Id, string Name, int Depth, EntityKind Kind, bool HasChildren, bool Open);

/// <summary>
/// What the window shows of the running game: whether the scene view is of its entities and not of the open scene's, which
/// ones are selected there and what's folded. Ones that are all entities of the open scene's file are selected in the
/// <see cref="SceneSession"/> along with it, so the hierarchy and the properties are of those. Any other is the game's own, and with
/// one of those among them nothing is selected in the session, so that no key or menu changes a part of what's selected.
/// </summary>
public sealed class LiveView(LiveGame game, SceneSession session)
{
    private static readonly IReadOnlyList<LiveRow> NoRows = [];

    private readonly HashSet<string> _folded = [];

    /// <summary>The rows of the game's own entities, by the open scene's key of what they're under, or by nothing at the top.</summary>
    private Dictionary<string, List<LiveRow>> _rows = new(StringComparer.Ordinal);
    private (int Shape, int Folds, int Scene, bool Searching) _rowsOf = (-1, 0, 0, false);
    private bool _listed;
    private bool _sceneShows = true;
    private (string? Selected, IReadOnlyList<string> Selection) _inScene = (null, []);
    private readonly HashSet<string> _picked = new(StringComparer.Ordinal);

    /// <summary>The entity a click with Shift selects from.</summary>
    private string? _anchor;
    private string? _scene = session.Name;
    private bool _linked;
    private bool _arrives;

    public LiveGame Game => game;

    /// <summary>Whether the hierarchy is filtered by a search, which opens every entity that has children.</summary>
    private bool Searching => session.Filter.Length > 0;

    /// <summary>The game's entities as the scene view draws them. It keeps up while the game shows.</summary>
    public LiveScene Scene { get; } = new(game.World);

    /// <summary>Which of the game's entities are the open scene's.</summary>
    public LiveOrigins Origins { get; } = new(game.World, session);

    /// <summary>Told when an entity is selected here, by whoever does it. The properties and the keys follow.</summary>
    public Action? Chosen { get; set; }

    /// <summary>Whether the running game is what the scene view is of, in place of the open scene.</summary>
    public bool Showing { get; private set; }

    /// <summary>
    /// Whether the scene view is of the running game. It isn't for the moment until the game has told of its entities for the
    /// first time, as there's nothing to see of it before that.
    /// </summary>
    public bool InView => Showing && game.Linked && (game.World.Tick is not null || Scene.Placed.Count > 0);

    /// <summary>Whether the game's entities are needed for a drag that they follow, whether they show or not.</summary>
    internal bool Drags
    {
        get;
        set
        {
            field = value;
            Watch();
        }
    }

    /// <summary>The id of the selected entity, or null. With several it's the one that was picked last. There's none while the open scene shows.</summary>
    public string? Selected { get; private set; }

    /// <summary>The id of every selected entity, in the order they were picked. It's another list whenever that changes.</summary>
    public IReadOnlyList<string> Selection { get; private set; } = [];

    /// <summary>What a click with Shift selects from: the last one that was picked by itself or added.</summary>
    public string? Anchor => _anchor is { } anchor && _picked.Contains(anchor) ? anchor : Selected;

    public bool IsSelected(string id) => _picked.Contains(id);

    /// <summary>Whether physics moves an entity and the game can hold that still, so it doesn't fall while it's dragged.</summary>
    internal bool Falls(string id) => game.CanHold && game.World.Entities.GetValueOrDefault(id) is { IsDynamic: true };

    /// <summary>
    /// Whether something selected is the game's own: one its code made, one from another scene or from inside a placed one, or
    /// one that's gone. The open scene's file has nothing to edit for it, so what it has now is what shows.
    /// </summary>
    public bool OnlyInGame => Selected is not null && session.Selected is null;

    /// <summary>The selected entity when it was selected somewhere other than the hierarchy, which then scrolls to it.</summary>
    public string? Revealed { get; private set; }

    /// <summary>Rises each time an entity is revealed, so revealing the same one twice scrolls to it twice.</summary>
    public int Reveals { get; private set; }

    /// <summary>Rises when an entity is folded or unfolded.</summary>
    public int Folds { get; private set; }

    /// <summary>The selected entity, or null when none is or it's gone.</summary>
    public LiveEntity? Entity => Selected is { } id ? game.World.Entities.GetValueOrDefault(id) : null;

    /// <summary>
    /// The game's own entities under one of the open scene's, by its key, or at the top for an empty one. Each comes before
    /// those under it, and what's under a folded one is left out.
    /// </summary>
    public IReadOnlyList<LiveRow> RowsUnder(string key)
    {
        var of = (game.World.Shape, Folds, session.Revision, Searching);
        if (_rowsOf != of)
        {
            _rowsOf = of;
            _rows = List();
        }

        return _rows.GetValueOrDefault(key) ?? NoRows;
    }

    /// <summary>Has the scene view be of the running game in place of the open scene, or of that again. What's selected stays, when both have it.</summary>
    public void Show(bool on)
    {
        if (on == Showing)
        {
            return;
        }

        Showing = on;
        Note();
        Put([]);
        Adopt();
        Watch();
    }

    /// <summary>
    /// Says whether the game's entities are listed, such as in the hierarchy, and whether the scene view is in sight, which
    /// needs them while it's of the game.
    /// </summary>
    public void List(bool listed, bool sceneShows)
    {
        _listed = listed;
        _sceneShows = sceneShows;
        Watch();
    }

    /// <summary>
    /// Selects an entity, or nothing for null, and has the scene view be of the game for it. With <paramref name="reveal"/>,
    /// such as for one picked in the scene view, the hierarchy opens its parents and scrolls to it.
    /// </summary>
    public void Select(string? id, bool reveal = false)
    {
        _anchor = id;
        SelectSeveral(id is null ? [] : [id], reveal);
    }

    /// <summary>Selects these entities, of which the last is the selected one, or nothing when there are none.</summary>
    public void SelectSeveral(IReadOnlyList<string> ids, bool reveal = false)
    {
        string[] picked = [.. ids.Distinct()];
        var keys = picked.Select(OwnKey).OfType<string>().ToList();
        if (picked.Length > 0 && keys.Count == picked.Length)
        {
            session.SelectSeveral(keys, reveal);
        }
        else
        {
            session.Select(null);
        }

        Note();
        Put(picked);
        if (picked.Length == 0)
        {
            return;
        }

        Showing = true;
        Watch();
        Chosen?.Invoke();
        if (reveal && OnlyInGame)
        {
            Reveal(picked[^1]);
        }
    }

    /// <summary>Adds an entity to the selected ones, or takes it out when it's one of them, as a click with Ctrl does.</summary>
    public void Pick(string id, bool reveal = false)
    {
        // What's selected in the open scene is what it's added to.
        Show(true);
        bool taken = _picked.Contains(id);
        SelectSeveral(taken ? [.. Selection.Where(other => other != id)] : [.. Selection, id], reveal && !taken);
        _anchor = taken ? Selected : id;
    }

    public void Toggle(string id)
    {
        _folded.SymmetricExceptWith([id]);
        Folds++;
    }

    /// <summary>
    /// Has the scene view show a game as soon as there is one, and the open scene again once there's none or another scene is
    /// opened. An entity of the open scene that's picked, such as in the hierarchy, is selected in the game too.
    /// </summary>
    public void Follow()
    {
        if (!game.Linked)
        {
            // The next run's entities are others, with the same ids.
            _folded.Clear();
            Scene.StopTrying();
        }

        if (!game.Linked || session.Name != _scene)
        {
            Show(false);
        }

        if (Showing && (session.Selected != _inScene.Selected || !ReferenceEquals(session.Selection, _inScene.Selection)))
        {
            Put([]);
        }

        // Not under a drag of the open scene, which would be left with another picture than it began in.
        _arrives = game.Linked && (_arrives || !_linked);
        _linked = game.Linked;
        if (_arrives && !session.Tries)
        {
            _arrives = false;
            Show(true);
        }

        _scene = session.Name;
        Note();
        Adopt();

        // Until a game that was looked at before tells anew, what it last told stays in view.
        if (!game.Linked || (Showing && game.World.Tick is not null))
        {
            Scene.Update();
        }
    }

    private void Watch() => game.Watch((Showing && _sceneShows) || _listed || Drags);

    /// <summary>
    /// Has the game's entities selected that the open scene's selected ones are. A game that takes in a changed file can make
    /// those anew, with other ids. Of several that are the game's own, those that are gone are left out.
    /// </summary>
    private void Adopt()
    {
        bool Gone(string id) => !game.World.Entities.ContainsKey(id);
        if (!Showing || (Selected is not null && !Selection.Any(Gone)))
        {
            return;
        }

        if (session.Selected is { } selected)
        {
            // Code can place a scene several times, and then it's the one that was picked.
            Put([.. session.Selection.OrderBy(key => key == selected)
                .Select(key => Origins.IdsOf(key) is var ids ? ids.FirstOrDefault(_picked.Contains) ?? ids.FirstOrDefault() : null).OfType<string>()]);
        }
        else if (Selection.Count > 1 && Selection.Where(id => !Gone(id)).ToArray() is { Length: > 0 } left)
        {
            Put(left);
        }
    }

    /// <summary>Notes what's selected in the open scene, to see when something else is.</summary>
    private void Note() => _inScene = (session.Selected, session.Selection);

    /// <summary>The scene that the selected entity is from, when that's another than the open one and there's a file to open for it.</summary>
    public string? OtherScene => Entity is { Path: not null, Scene: { } scene } && scene != session.Name && session.Names.Contains(scene) ? scene : null;

    /// <summary>Opens the scene that the selected entity is from, with it selected there.</summary>
    public void OpenOtherScene()
    {
        if (OtherScene is { } scene && Entity?.Path is { } path)
        {
            session.Open(scene);
            session.Select(path, reveal: true);
        }
    }

    /// <summary>The path of the open scene's own entity that one of the game's is, or null when it's none of those.</summary>
    private string? OwnKey(string id) => Origins.KeyOf(id) is { } key && session.Scene?.Find(key) is not null ? key : null;

    /// <summary>Makes these the selected entities, the last of them the one that was picked last.</summary>
    private void Put(IReadOnlyList<string> ids)
    {
        if (!Selection.SequenceEqual(ids))
        {
            Selection = ids;
            _picked.Clear();
            _picked.UnionWith(ids);
        }

        Selected = ids.LastOrDefault();
        Revealed = null;
    }

    /// <summary>Has the hierarchy open the parents of one of the game's own entities and scroll to it.</summary>
    private void Reveal(string id)
    {
        Revealed = Origins.KeyOf(id) ?? id;
        Reveals++;
        bool opened = false;
        var seen = new HashSet<string>(StringComparer.Ordinal) { id };

        // A game can put entities in a ring by mistake, so each parent is only gone through once.
        for (string? above = Entity?.Parent; above is not null && seen.Add(above); above = game.World.Entities.GetValueOrDefault(above)?.Parent)
        {
            if (Origins.KeyOf(above) is { } key)
            {
                session.Unfold(key);
                break;
            }

            opened |= _folded.Remove(above);
        }

        if (opened)
        {
            Folds++;
        }
    }

    private Dictionary<string, List<LiveRow>> List()
    {
        var entities = game.World.Entities;
        var own = entities.Values
            .Where(entity => Origins.KeyOf(entity.Id) is null)
            .OrderBy(entity => entity.Name, HierarchyRows.ByName)
            .ThenBy(entity => entity.Number)
            .ToLookup(entity => entity.Parent is { } parent && entities.ContainsKey(parent) ? parent : "");
        var rows = new Dictionary<string, List<LiveRow>>(StringComparer.Ordinal);
        foreach (var under in own)
        {
            // What's under another of the game's own comes along with that one.
            if ((under.Key.Length == 0 ? "" : Origins.KeyOf(under.Key)) is not { } key)
            {
                continue;
            }

            if (!rows.TryGetValue(key, out var there))
            {
                rows.Add(key, there = []);
            }

            var waiting = new Stack<(LiveEntity Entity, int Depth)>(under.Reverse().Select(entity => (entity, 0)));
            while (waiting.TryPop(out var next))
            {
                var (entity, depth) = next;
                bool parent = own.Contains(entity.Id);
                bool open = parent && (Searching || !_folded.Contains(entity.Id));
                there.Add(new LiveRow(entity.Id, entity.Name, depth, KindOf(entity), parent, open));
                if (open)
                {
                    foreach (var child in own[entity.Id].Reverse())
                    {
                        waiting.Push((child, depth + 1));
                    }
                }
            }
        }

        return rows;
    }

    private static EntityKind KindOf(LiveEntity entity) =>
        entity.Components.ContainsKey(LiveWorld.Model) ? EntityKind.Model
        : entity.Components.ContainsKey(LiveWorld.Transform) ? EntityKind.Place
        : EntityKind.Data;
}
