namespace SuperEditor.Commands;

/// <summary>
/// Adds an entity to a scene file that's a copy of another, with everything under it. It's told the copy's path, so it
/// does the same every time: whoever asks for a copy picks a name for it.
/// </summary>
public sealed class SceneCopyCommand : IEditorCommand
{
    public string Name => "scene copy";

    public string Arguments => "<scene> <entity> <new entity>";

    public string Summary => "Copies an entity with everything under it to a new path in the same scene.";

    public string Example => "scene copy crypt door side-door";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string to = call.Arguments.Next();
        call.Arguments.End();
        tree.Copy(entity, to);
        return new CommandResult(true, $"{tree.Name}: {to} is added, a copy of {entity}.");
    }
}
