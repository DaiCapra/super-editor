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
        // The hierarchy's rows, with nothing folded: the same order a person sees.
        IReadOnlyList<HierarchyRow> rows = scene is null ? [] : HierarchyRows.Of(scene, _ => false);
        IEnumerable<string> wrong = problems.Count == 0 ? [] : problems.Prepend("");
        return [name, .. rows.Select(row => Line(row, scene!.Find(row.Path)!)), .. wrong];
    }

    /// <summary>An entity and what it has, such as <c>door: transform {"position":[0,1,0]}, model "models/door.glb"</c>.</summary>
    private static string Line(HierarchyRow row, SceneEntity entity)
    {
        var components = entity.Components.Select(component => $"{component.Key} {JsonValues.OneLine(component.Value)}");
        string all = string.Join(", ", entity.PlacedScene is { } placed ? components.Prepend($"{SceneNames.WordFor(placed)} {JsonValues.Text(SceneNames.Plain(placed))}") : components);
        return $"{new string(' ', (row.Depth + 1) * Indent)}{row.Name}{(all.Length == 0 ? "" : ": ")}{all}";
    }
}
