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
}

/// <summary>One row of the hierarchy: an entity, how deep it is, and whether its children show under it.</summary>
/// <param name="Note">What to say after the name: the scene a placed scene's entity places.</param>
public sealed record HierarchyRow(string Path, string Name, int Depth, EntityKind Kind, string? Note, bool HasChildren, bool Open);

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
    /// that <paramref name="isCollapsed"/> says is closed.
    /// </summary>
    public static IReadOnlyList<HierarchyRow> Of(Scene scene, Func<string, bool> isCollapsed)
    {
        var rows = new List<HierarchyRow>();
        Add(scene.Entities, 0, isCollapsed, rows);
        return rows;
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

    private static void Add(IReadOnlyList<SceneEntity> entities, int depth, Func<string, bool> isCollapsed, List<HierarchyRow> rows)
    {
        foreach (var entity in entities.OrderBy(entity => entity.Name, ByName).ThenBy(entity => entity.Name, StringComparer.Ordinal))
        {
            bool open = entity.Children.Count > 0 && !isCollapsed(entity.Path);
            rows.Add(new HierarchyRow(entity.Path, entity.Name, depth, KindOf(entity), entity.PlacedScene, entity.Children.Count > 0, open));
            if (open)
            {
                Add(entity.Children, depth + 1, isCollapsed, rows);
            }
        }
    }

    private static EntityKind KindOf(SceneEntity entity) => entity switch
    {
        { PlacedScene: not null } => EntityKind.Scene,
        { HasModel: true } => EntityKind.Model,
        { HasTransform: true } => EntityKind.Place,
        _ => EntityKind.Data,
    };
}
