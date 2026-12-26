using SuperEditor.Hierarchy;
using SuperEditor.Records;

namespace SuperEditor.Live;

/// <summary>One row of the running game's tree.</summary>
/// <param name="Id">The entity's id.</param>
/// <param name="Note">What tells it from others of the same name, or null when its place in a scene does.</param>
public sealed record LiveRow(string Id, string Name, int Depth, EntityKind Kind, string? Note, bool HasChildren, bool Open);

/// <summary>
/// What the window shows of the running game: whether its entities have the place of the open scene's, which one is
/// selected and what's folded. It only looks, so the scene stays as it was behind it.
/// </summary>
public sealed class LiveView(LiveGame game, RecordSession records, SceneSession session)
{
    private readonly HashSet<string> _folded = [];
    private IReadOnlyList<LiveRow> _rows = [];
    private int _shape = -1;
    private int _rowFolds;
    private string? _inScene;

    public LiveGame Game => game;

    /// <summary>Whether the running game shows in place of the open scene.</summary>
    public bool Showing { get; private set; }

    /// <summary>The id of the selected entity, or null.</summary>
    public string? Selected { get; private set; }

    /// <summary>Rises when an entity is folded or unfolded.</summary>
    public int Folds { get; private set; }

    /// <summary>The selected entity, or null when none is or it's gone.</summary>
    public LiveEntity? Entity => Selected is { } id ? game.World.Entities.GetValueOrDefault(id) : null;

    /// <summary>The game's entities as a tree, those under a folded one left out.</summary>
    public IReadOnlyList<LiveRow> Rows
    {
        get
        {
            if (_shape != game.World.Shape || _rowFolds != Folds)
            {
                _shape = game.World.Shape;
                _rowFolds = Folds;
                _rows = List();
            }

            return _rows;
        }
    }

    /// <summary>Shows the running game in place of the scene and the records, or puts it away.</summary>
    public void Show(bool on)
    {
        if (on)
        {
            records.Show(false);
            _inScene = session.Selected;
        }

        Showing = on;
        game.Watch(on);
    }

    public void Select(string id) => Selected = id;

    public void Toggle(string id)
    {
        if (!_folded.Remove(id))
        {
            _folded.Add(id);
        }

        Folds++;
    }

    /// <summary>
    /// Puts the running game away once there is none, and when something else asks to be seen: a record, or an entity
    /// picked in the scene view.
    /// </summary>
    public void Follow()
    {
        if (!game.Linked)
        {
            // The next run's entities are others, with the same ids.
            Selected = null;
            _folded.Clear();
        }

        if (Showing && (!game.Linked || records.Showing || (session.Selected is { } picked && picked != _inScene)))
        {
            Show(false);
        }

        _inScene = session.Selected;
    }

    private List<LiveRow> List()
    {
        var entities = game.World.Entities;
        var under = entities.Values
            .OrderBy(entity => entity.Name, HierarchyRows.ByName)
            .ThenBy(entity => entity.Number)
            .ToLookup(entity => entity.Parent is { } parent && entities.ContainsKey(parent) ? parent : "");
        var rows = new List<LiveRow>(entities.Count);
        var waiting = new Stack<(LiveEntity Entity, int Depth)>(under[""].Reverse().Select(entity => (entity, 0)));
        while (waiting.TryPop(out var next))
        {
            var (entity, depth) = next;
            bool parent = under.Contains(entity.Id);
            bool open = !_folded.Contains(entity.Id);
            rows.Add(new LiveRow(entity.Id, entity.Name, depth, KindOf(entity), entity.Path is null ? entity.Id : null, parent, open));
            if (parent && open)
            {
                foreach (var child in under[entity.Id].Reverse())
                {
                    waiting.Push((child, depth + 1));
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
