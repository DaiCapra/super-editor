using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Which scenes entities place, and whether they can be placed in a scene.</summary>
public static class PlacedScenes
{
    /// <summary>The scenes that entities place, with the ones under them.</summary>
    public static IEnumerable<string> In(IReadOnlyList<SceneEntity> entities) =>
        entities.SelectMany(entity => In(entity.Children).Concat(entity.PlacedScene is { } placed ? [placed] : []));

    /// <summary>
    /// Refuses a scene that isn't there, and one that has the scene it would go in inside it, as that would never end.
    /// </summary>
    public static void Check(CommandCall call, string placed, string scene)
    {
        var first = SceneTree.Of(call, placed);
        if (placed == scene)
        {
            throw new CommandRefused($"{scene} can't be placed in itself, as that would never end.");
        }

        var names = call.Scenes.Names();
        var seen = new HashSet<string>(StringComparer.Ordinal) { placed };
        var left = new Queue<SceneTree>([first]);
        while (left.TryDequeue(out var tree))
        {
            foreach (string inside in In(tree.Read()?.Entities ?? []).Where(names.Contains).Where(seen.Add))
            {
                if (inside == scene)
                {
                    throw new CommandRefused($"{placed} has {scene} placed in it, straight away or through another scene, so placing it in {scene} would never end.");
                }

                left.Enqueue(SceneTree.Of(call, inside));
            }
        }
    }
}
