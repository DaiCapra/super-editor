using System.Globalization;
using SuperEditor.Scenes;

namespace SuperEditor.Hierarchy;

/// <summary>What an entity is, as far as the hierarchy's icons can tell.</summary>
public enum EntityKind
{
    /// <summary>It has a model.</summary>
    Model,

    /// <summary>It has a place in the world and no model, such as a spawn point.</summary>
    Place,

    /// <summary>It has no place in the world, such as a score.</summary>
    Data,

    /// <summary>It places another scene.</summary>
    Scene,

    /// <summary>It places a prefab.</summary>
    Prefab,
}

/// <summary>One row of the hierarchy: an entity, how deep it is, and whether its children show under it.</summary>
/// <param name="Note">What to say after the name: the scene a placed scene's entity places.</param>
/// <param name="Placed">
/// Whether the entity is inside a scene that the open one places. What's changed of it is changed in that place only, and
/// it can't be renamed or put under another one, as its place in the tree is that of the placed scene's own file.
/// </param>
/// <param name="TakenOut">Whether the open scene takes the entity out of the one it places, so only this row is left of it.</param>
public sealed record HierarchyRow(string Path, string Name, int Depth, EntityKind Kind, string? Note, bool HasChildren, bool Open, bool Placed = false, bool TakenOut = false)
{
    /// <summary>Whether only the running game has the entity, whose id is then its <see cref="Path"/>.</summary>
    public bool InGame { get; init; }

    /// <summary>Whether the open scene's file changes something of it that a placed scene or a prefab has.</summary>
    public bool Changed { get; init; }

    /// <summary>Whether a search only shows the row because one under it matches, so it's not selected with the matches.</summary>
    public bool Context { get; init; }
}

/// <summary>Lays a scene's tree out as the rows the hierarchy shows.</summary>
public static class HierarchyRows
{
    /// <summary>
    /// Names in the order people expect, with <c>tree-2</c> before <c>tree-10</c>. A file's own order means nothing, so
    /// siblings show by name.
    /// </summary>
    internal static readonly StringComparer ByName = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering);

    /// <summary>
    /// A row for each entity, parents before their children and siblings by name, leaving out what's under an entity
    /// that <paramref name="isCollapsed"/> says is closed. A scene laid out with what it places has rows for the
    /// entities inside the placed scenes too.
    /// </summary>
    /// <param name="file">
    /// The scene as its file has it, when <paramref name="scene"/> is that with what it places laid out. An entity that
    /// stands for the one at the top of the scene it places only says there that it places one.
    /// </param>
    /// <param name="takenOut">What the scene takes out of the ones it places, by the path of the entity it was under, for a row each.</param>
    public static IReadOnlyList<HierarchyRow> Of(Scene scene, Func<string, bool> isCollapsed, Scene? file = null, Func<string, IReadOnlyList<SceneEntity>>? takenOut = null)
    {
        var rows = new List<HierarchyRow>();
        var changed = new Dictionary<string, (bool Any, IReadOnlySet<string> Inside)?>(StringComparer.Ordinal);
        Add(scene.Entities, [], 0);
        return rows;

        // What the file changes of what an entity places, or null for one that places nothing.
        (bool Any, IReadOnlySet<string> Inside)? ChangesOf(string owner)
        {
            if (!changed.TryGetValue(owner, out var known))
            {
                changed[owner] = known = file?.Find(owner) is { PlacedScene: not null } placing ? (PlacedChanges.Of(placing).Count > 0, PlacedChanges.Inside(placing)) : null;
            }

            return known;
        }

        void Add(IReadOnlyList<SceneEntity> entities, IReadOnlyList<SceneEntity> gone, int depth)
        {
            foreach (var entity in entities.Concat(gone).OrderBy(entity => entity.Name, ByName).ThenBy(entity => entity.Name, StringComparer.Ordinal))
            {
                if (gone.Contains(entity))
                {
                    rows.Add(new HierarchyRow(entity.Path, entity.Name, depth, KindOf(entity), "taken out", HasChildren: false, Open: false, Placed: true, TakenOut: true));
                    continue;
                }

                var left = takenOut?.Invoke(entity.Path) ?? [];
                bool any = entity.Children.Count + left.Count > 0;
                bool open = any && !isCollapsed(entity.Path);
                string? places = entity.PlacedScene ?? file?.Find(entity.Path)?.PlacedScene;
                string owner = WholeScene.OwnerOf(entity.Path);
                rows.Add(new HierarchyRow(entity.Path, entity.Name, depth, places is null ? KindOf(entity) : PlacedKind(places), places is null ? null : SceneNames.Plain(places), any, open, owner != entity.Path)
                {
                    Changed = ChangesOf(owner) is { } changes && (owner == entity.Path ? changes.Any : changes.Inside.Contains(WholeScene.PathInside(entity.Path)!)),
                });
                if (open)
                {
                    Add(entity.Children, left, depth + 1);
                }
            }
        }
    }

    /// <summary>The rows whose names have this in them, in any case, each with the rows it's under.</summary>
    internal static IReadOnlyList<HierarchyRow> Matching(IReadOnlyList<HierarchyRow> rows, string query)
    {
        var found = new List<HierarchyRow>();

        // Going up from the bottom, a row that's less deep than one that was kept is what that one is under.
        int above = 0;
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            var row = rows[i];
            bool matches = row.Name.Contains(query, StringComparison.OrdinalIgnoreCase);
            if (matches || row.Depth < above)
            {
                found.Add(row with { Open = row.HasChildren, Context = !matches });
                above = row.Depth;
            }
        }

        found.Reverse();
        return found;
    }

    /// <summary>
    /// The row this many below another one, or above it for a negative number, stopping at the ends. From none it's the
    /// first going down and the last going up, and without rows it's null.
    /// </summary>
    internal static string? Step(string[] rows, string? from, int step)
    {
        int at = Array.IndexOf(rows, from);
        int to = at < 0 ? (step > 0 ? 0 : rows.Length - 1) : Math.Clamp(at + step, 0, rows.Length - 1);
        return rows.ElementAtOrDefault(to);
    }

    private static EntityKind PlacedKind(string placed) => SceneNames.IsPrefab(placed) ? EntityKind.Prefab : EntityKind.Scene;

    private static EntityKind KindOf(SceneEntity entity) => entity switch
    {
        { PlacedScene: { } placed } => PlacedKind(placed),
        { HasModel: true } => EntityKind.Model,
        { HasTransform: true } => EntityKind.Place,
        _ => EntityKind.Data,
    };
}
