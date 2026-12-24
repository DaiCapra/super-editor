using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>Copies a content record, comments and all, to one with another id in the same catalog.</summary>
public sealed class RecordCopyCommand : IEditorCommand
{
    public string Name => "copy";

    public string Arguments => "<record> <id>";

    public string Summary => "Copies a content record to a new one with another id, in a file beside it.";

    public string Example => "copy items/axe hatchet";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var record = call.Records.Find(call.Arguments.Next());
        var copy = NewRecord.Beside(call, record, call.Arguments.Next());
        call.Arguments.End();
        call.Values.SetText(copy.File, JsonText.Set(call.Values.Text(record.File)!, ["id"], JsonValues.Text(copy.Id)));
        return new CommandResult(true, $"{copy.Name} is a copy of {record.Name}, in {copy.File}.");
    }
}
