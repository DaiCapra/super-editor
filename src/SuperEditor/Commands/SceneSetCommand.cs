namespace SuperEditor.Commands;

/// <summary>Sets a component of an entity, or one value in it, in the entity's scene file.</summary>
public sealed class SceneSetCommand : IEditorCommand
{
    public string Name => "scene set";

    public string Arguments => "<scene> <entity> <component.value> <json>";

    public string Summary => "Sets a value of an entity in a scene file, or a whole component when it's named alone.";

    public string Example => "scene set crypt door/handle transform.position [1, 0, 2]";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var value = SceneValue.Next(call);
        string json = call.Arguments.Rest();
        if (!JsonValues.IsValue(json))
        {
            throw new CommandRefused($"{json} isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].");
        }

        return new CommandResult(true, value.Set(json) ? $"{value.Name} is {json}." : $"{value.Name} is already {json}.");
    }
}
