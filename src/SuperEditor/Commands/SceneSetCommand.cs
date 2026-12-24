namespace SuperEditor.Commands;

/// <summary>Sets a component of an entity, or one value in it, in the entity's scene file.</summary>
public sealed class SceneSetCommand() : EditorCommand(
    "scene set",
    "<scene> <entity> <component.value> <json>",
    "Sets a value of an entity in a scene file, or a whole component when it's named alone.",
    "scene set crypt door/handle transform.position [1, 0, 2]")
{
    public override CommandResult Run(CommandCall call)
    {
        var value = SceneValue.Next(call);
        string json = call.Arguments.Json();
        return new CommandResult(true, value.Set(json) ? $"{value.Name} is {json}." : $"{value.Name} is already {json}.");
    }
}
