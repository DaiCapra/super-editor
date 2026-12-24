namespace SuperEditor.Commands;

/// <summary>Takes a field out of a content record's file, or one inside another, so that its default holds again.</summary>
public sealed class RecordUnsetCommand : IEditorCommand
{
    public string Name => "unset";

    public string Arguments => "<record> <field>";

    public string Summary => "Removes a field from a content record, or one inside another field, so that it has its default again. Several records are written as a list, as for set.";

    public string Example => "unset items/axe chopPower";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var values = RecordValue.Next(call);
        call.Arguments.End();
        var there = values.Where(value => value.IsSet).ToList();
        if (there.Count == 0)
        {
            throw new CommandRefused(values.Count == 1
                ? $"{values[0].Name} isn't set, so there's nothing to remove."
                : $"{values[0].Field} isn't set in any of them, so there's nothing to remove.");
        }

        if (there.Find(value => value.IsRequired) is { } required)
        {
            throw new CommandRefused($"{required.Name} has no default, so it has to stay.");
        }

        foreach (var value in there)
        {
            value.Remove();
        }

        string what = values.Count == 1 ? values[0].Name : $"{values[0].Field} in {there.Count} {(there.Count == 1 ? "record" : "records")}";
        return new CommandResult(true, there[0].IsEntry ? $"{what} is no longer set." : $"{what} is back to its default.");
    }
}
