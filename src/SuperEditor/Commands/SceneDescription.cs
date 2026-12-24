using SuperEditor.Files;
using SuperEditor.Hierarchy;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// A scene as text, for an agent that can't see the window: its name, each entity under its parent with its components,
/// and what's wrong with the files.
/// </summary>
public static class SceneDescription
{
    private const int Indent = 2;

    /// <summary>The scene a session has open.</summary>
    public static IReadOnlyList<string> Of(SceneSession session) =>
        session.Name is { } name ? Of(name, session.Scene, session.Problems) : ["The project has no scenes yet."];

    /// <param name="scene">What the scene's file holds, or null when it can't be read as a scene.</param>
    /// <param name="problems">What's wrong with the files.</param>
    public static IReadOnlyList<string> Of(string name, Scene? scene, IReadOnlyList<string> problems)
    {
        var lines = new List<string> { name };
        if (scene is not null)
        {
            // The hierarchy's rows, with nothing folded: the same order a person sees.
            foreach (var row in HierarchyRows.Of(scene, _ => false))
            {
                string components = Components(scene.Find(row.Path)!);
                lines.Add($"{new string(' ', (row.Depth + 1) * Indent)}{row.Name}{(components.Length == 0 ? "" : ": ")}{components}");
            }
        }

        if (problems.Count > 0)
        {
            lines.Add("");
            lines.AddRange(problems);
        }

        return lines;
    }

    /// <summary>What an entity has, such as <c>transform {"position":[0,1,0]}, model "models/door.glb"</c>.</summary>
    private static string Components(SceneEntity entity)
    {
        var components = entity.Components.Select(component => $"{component.Key} {JsonValues.OneLine(component.Value)}");
        return string.Join(", ", entity.PlacedScene is { } placed ? components.Prepend($"scene {JsonValues.Text(placed)}") : components);
    }
}
