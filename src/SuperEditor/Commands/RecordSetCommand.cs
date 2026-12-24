namespace SuperEditor.Commands;

/// <summary>Sets a field of a content record, or one inside another, in the file of the record or of each of several.</summary>
public sealed class RecordSetCommand : IEditorCommand
{
    public string Name => "set";

    public string Arguments => "<record> <field> <json>";

    public string Summary => "Sets a field of a content record, or one inside another field, such as healing.amount. Several records are written as a list, such as [\"items/axe\", \"items/torch\"].";

    public string Example => "set items/axe chopPower 4";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var values = RecordValue.Next(call);
        string json = call.Arguments.Json();
        int changed = values.Count(value => value.Set(json));
        string name = values[0].Name;
        return new CommandResult(true, values.Count == 1
            ? changed == 1 ? $"{name} is {json}." : $"{name} is already {json}."
            : $"{values[0].Field} is {json} in {values.Count} records{(changed == values.Count ? "" : $", {values.Count - changed} of which had that already")}.");
    }
}
