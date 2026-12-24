namespace SuperEditor.Commands;

/// <summary>Takes a component away from an entity, or one value out of it, in the entity's scene file.</summary>
public sealed class SceneUnsetCommand() : EditorCommand(
    "scene unset",
    "<scene> <entity> <component.value>",
    "Removes a value of an entity from a scene file, or a whole component when it's named alone.",
    "scene unset crypt door/handle transform.scale")
{
    public override CommandResult Run(CommandCall call)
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
