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
    private static readonly StringComparer ByName = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering);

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

    private static EntityKind KindOf(SceneEntity entity)
    {
        if (entity.PlacedScene is not null)
        {
            return EntityKind.Scene;
        }

        if (entity.HasModel)
        {
            return EntityKind.Model;
        }

        return entity.Has(SceneTransform.Component) ? EntityKind.Place : EntityKind.Data;
    }
}
