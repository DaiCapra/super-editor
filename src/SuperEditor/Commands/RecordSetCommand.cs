namespace SuperEditor.Commands;

/// <summary>Sets a field of a content record, or one inside another, in the record's file.</summary>
public sealed class RecordSetCommand : IEditorCommand
{
    public string Name => "set";

    public string Arguments => "<record> <field> <json>";

    public string Summary => "Sets a field of a content record, or one inside another field, such as healing.amount.";

    public string Example => "set items/axe chopPower 4";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var value = RecordValue.Next(call);
        string json = call.Arguments.Json();
        return new CommandResult(true, value.Set(json) ? $"{value.Name} is {json}." : $"{value.Name} is already {json}.");
    }
}
