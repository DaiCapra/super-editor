using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Adds an entity to a scene file that places another scene, such as a torch in a room.</summary>
public sealed class ScenePlaceCommand : IEditorCommand
{
    public string Name => "scene place";

    public string Arguments => "<scene> <placed scene> <entity>";

    public string Summary => "Places a scene in another one, on a new entity.";

    public string Example => "scene place crypt props/torch torch-back";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string placed = call.Arguments.Next();
        string entity = call.Arguments.Next();
        call.Arguments.End();
        PlacedScenes.Check(call, placed, tree.Name);

        // The transform is empty, so it changes nothing of the placed scene's, and it's what makes the entity one that can be moved.
        tree.Add(entity, $$"""{ "{{SceneReader.SceneKey}}": {{JsonValues.Text(placed)}}, "{{SceneTransform.Component}}": {} }""");
        return new CommandResult(true, $"{tree.Name}: {entity} is added and places {placed}.");
    }
}
