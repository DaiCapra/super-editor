using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Checking;

/// <summary>
/// Finds the mistakes in a project's scene files that the editor's own reader knows, for when no game says what they are,
/// and which entity a mistake is about that a game found. <see cref="ContentCheck"/> decides who says what.
/// </summary>
public static class SceneCheck
{
    /// <summary>The mistakes in every scene of the folder, each in the file it's in.</summary>
    public static IReadOnlyList<ContentProblem> Of(SceneFolder scenes, ProjectFolder project)
    {
        try
        {
            return [.. scenes.Names().SelectMany(name => new SceneFiles(scenes, name, null).Own.Select(problem => Problem(project.NameOf(scenes.FileOf(name)), problem)))];
        }
        catch (Exception e) when (TextFiles.IsFailure(e))
        {
            // A file that can't be read is a mistake of its own scene, so this is a folder that can't be.
            return [new ContentProblem(project.NameOf(scenes.Root), null, $"The scenes couldn't be read: {e.Message}")];
        }
    }

    /// <summary>
    /// A mistake that the game found in a scene's file, with the entity it's about. The game begins it with the entity's
    /// path, as in <c>door/handle model must be text</c>, and of an entity the scene didn't get for the mistake it's the one
    /// that would have it under it.
    /// </summary>
    /// <param name="scene">What the file holds, or null when it can't be read as a scene.</param>
    public static ContentProblem About(ContentProblem problem, Scene? scene)
    {
        // A name can have a space in it, so it's the longest path that fits. An entity further down has another mistake.
        var about = scene?.All
            .Where(entity => entity.Line <= (problem.Line ?? int.MaxValue) && Begins(problem.Text, entity.Path))
            .MaxBy(entity => entity.Path.Length);
        return problem with { Entity = about?.Path, Field = FieldOf(about?.Path) ?? (problem.Field == SceneReader.EntitiesKey ? problem.Field : null) };
    }

    private static bool Begins(string text, string path) =>
        text.Length > path.Length && text[path.Length] is ' ' or ScenePath.Separator && text.StartsWith(path, StringComparison.Ordinal);

    private static ContentProblem Problem(string file, SceneProblem problem) =>
        new(file, problem.Line, problem.Message) { Entity = problem.Entity, Field = FieldOf(problem.Entity) };

    /// <summary>An entity's place in its file, so that a problem stands until something in the entity changes.</summary>
    private static string? FieldOf(string? entity) =>
        entity is null ? null : $"{SceneReader.EntitiesKey}.{entity.Replace($"{ScenePath.Separator}", $".{SceneReader.ChildrenKey}.")}";
}
