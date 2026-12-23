namespace SuperEditor.Commands;

/// <summary>Takes a component away from an entity, or one value out of it, in the entity's scene file.</summary>
public sealed class SceneUnsetCommand : IEditorCommand
{
    public string Name => "scene unset";

    public string Arguments => "<scene> <entity> <component.value>";

    public string Summary => "Removes a value of an entity from a scene file, or a whole component when it's named alone.";

    public string Example => "scene unset crypt door/handle transform.scale";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var value = SceneValue.Next(call);
        call.Arguments.End();
        if (!value.Remove())
        {
            throw new CommandRefused($"{value.Name} isn't set, so there's nothing to remove.");
        }

        return new CommandResult(true, $"{value.Name} is no longer set.");
    }
}
