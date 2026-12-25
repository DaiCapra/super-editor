using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Checking;

/// <summary>
/// Finds the mistakes in a project's scene files that the editor's own reader knows, as a game doesn't look at those yet.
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

    /// <summary>The field is the entity's place in the file, so the problem stands until something in the entity changes.</summary>
    private static ContentProblem Problem(string file, SceneProblem problem) => new(file, problem.Line, problem.Message)
    {
        Entity = problem.Entity,
        Field = problem.Entity is { } path
            ? $"{SceneReader.EntitiesKey}.{path.Replace($"{ScenePath.Separator}", $".{SceneReader.ChildrenKey}.")}"
            : null,
    };
}
