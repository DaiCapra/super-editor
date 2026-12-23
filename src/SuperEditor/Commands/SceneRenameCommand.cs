using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Gives an entity of a scene file another name, in the components that name it too.</summary>
public sealed class SceneRenameCommand : IEditorCommand
{
    public string Name => "scene rename";

    public string Arguments => "<scene> <entity> <name>";

    public string Summary => "Gives an entity another name, and changes the components that name it by its path.";

    public string Example => "scene rename crypt door gate";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string name = call.Arguments.Next();
        call.Arguments.End();
        tree.Rename(entity, name);
        string path = ScenePath.Join(ScenePath.ParentOf(entity) ?? "", name);
        return new CommandResult(true, $"{tree.Name}: {entity} is {path} now.{SceneMoveCommand.Follow(tree, entity, path)}");
    }
}
