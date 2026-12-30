using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// Writes the one command that gives entities of a scene other transforms, for what's dragged in the scene view or put on
/// the floor. It names only the values that change, so one that an entity has from the scene it places stays that scene's.
/// </summary>
public static class SceneArrangement
{
    /// <summary>
    /// The command, or null when nothing changes. One entity's position is set by itself, as a form sets it, and anything
    /// else is arranged.
    /// </summary>
    public static string? Command(string scene, WholeScene whole, IReadOnlyDictionary<string, TransformValues> transforms)
    {
        var changes = transforms
            .Select(one => (Path: one.Key, Changes: ChangesOf(whole.Scene.Find(one.Key), one.Value)))
            .Where(one => one.Changes.Count > 0)
            .ToArray();
        return changes switch
        {
            [] => null,
            [(var path, [(SceneTransform.Position, var position)])] =>
                SceneValue.Command(scene, path, $"{SceneTransform.Component}.{SceneTransform.Position}", position),
            _ => $"scene arrange {CommandArguments.Written(scene)} {Object(changes.Select(one => (WholeScene.PathOf(one.Path), Object(one.Changes))))}",
        };
    }

    /// <summary>The values an entity gets that aren't what it has, by their names and as a file has them.</summary>
    private static List<(string Name, string Json)> ChangesOf(SceneEntity? entity, TransformValues to)
    {
        var changes = new List<(string, string)>();
        if (entity is null || SceneTransform.Values(entity) is not { } from)
        {
            return changes;
        }

        if (to.Position != from.Position)
        {
            changes.Add((SceneTransform.Position, SceneTransform.Json(to.Position)));
        }

        if (to.Rotation != from.Rotation)
        {
            changes.Add((SceneTransform.Rotation, SceneTransform.Json(to.Rotation)));
        }

        if (to.Scale != from.Scale)
        {
            changes.Add((SceneTransform.Scale, SceneTransform.ScaleJson(to.Scale, three: SceneTransform.HasThreeScales(entity))));
        }

        return changes;
    }

    private static string Object(IEnumerable<(string Name, string Json)> values) =>
        $"{{{string.Join(", ", values.Select(value => $"{JsonValues.Text(value.Name)}: {value.Json}"))}}}";
}
