namespace SuperEditor.Commands;

/// <summary>Takes a field out of a content record's file, or one inside another, so that its default holds again.</summary>
public sealed class RecordUnsetCommand : IEditorCommand
{
    public string Name => "unset";

    public string Arguments => "<record> <field>";

    public string Summary => "Removes a field from a content record, or one inside another field, so that it has its default again.";

    public string Example => "unset items/axe chopPower";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var value = RecordValue.Next(call);
        call.Arguments.End();
        if (!value.IsSet)
        {
            throw new CommandRefused($"{value.Name} isn't set, so there's nothing to remove.");
        }

        if (value.IsRequired)
        {
            throw new CommandRefused($"{value.Name} has no default, so it has to stay.");
        }

        value.Remove();
        return new CommandResult(true, value.IsEntry ? $"{value.Name} is no longer set." : $"{value.Name} is back to its default.");
    }
}
