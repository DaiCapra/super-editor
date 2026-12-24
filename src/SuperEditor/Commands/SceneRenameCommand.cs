namespace SuperEditor.Commands;

/// <summary>Gives an entity of a scene file another name, in the components that name it too.</summary>
public sealed class SceneRenameCommand() : EditorCommand(
    "scene rename",
    "<scene> <entity> <name>",
    "Gives an entity another name, and changes the components that name it by its path.",
    "scene rename crypt door gate")
{
    public override CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string name = call.Arguments.Next();
        call.Arguments.End();
        return SceneMoveCommand.Moved(tree, entity, tree.Rename(entity, name));
    }
}
