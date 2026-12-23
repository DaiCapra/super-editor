using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// Adds an entity to a scene file. It gets a place in the world unless it's told what to have, so that it shows in the
/// scene view and can be moved there.
/// </summary>
public sealed class SceneAddCommand : IEditorCommand
{
    private const string AtItsParent = $$"""{ "{{SceneTransform.Component}}": {} }""";

    public string Name => "scene add";

    public string Arguments => "<scene> <entity> [<json>]";

    public string Summary => "Adds an entity to a scene file, with the components in the JSON or else only a transform.";

    public string Example => "scene add crypt door/knocker { \"transform\": { \"position\": [0, 1.4, 0.1] } }";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string json = call.Arguments.Any ? call.Arguments.Rest() : AtItsParent;
        CheckEntity(call, tree.Name, json);
        tree.Add(entity, json);
        return new CommandResult(true, $"{tree.Name}: {entity} is added.");
    }

    private static void CheckEntity(CommandCall call, string scene, string json)
    {
        if (!JsonValues.IsValue(json) || !JsonValues.IsObject(json))
        {
            throw new CommandRefused($"{json} isn't an entity's components, which are one JSON object, such as {AtItsParent}.");
        }

        // It may have children and place scenes, and what's wrong with one of those is best said before it's in the file.
        var read = SceneReader.Read($$"""{ "{{SceneReader.EntitiesKey}}": { "new": {{json}} } }""");
        if (read.Problems is [var problem, ..])
        {
            throw new CommandRefused(problem.Message);
        }

        foreach (string placed in PlacedScenes.In(read.Scene?.Entities ?? []))
        {
            PlacedScenes.Check(call, placed, scene);
        }
    }
}
