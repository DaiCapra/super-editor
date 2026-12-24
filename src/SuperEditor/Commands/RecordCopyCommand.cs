using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>Copies a content record, comments and all, to one with another id in the same catalog.</summary>
public sealed class RecordCopyCommand() : EditorCommand(
    "copy",
    "<record> <id>",
    "Copies a content record to a new one with another id, in a file beside it.",
    "copy items/axe hatchet")
{
    public override CommandResult Run(CommandCall call)
    {
        var record = call.Records.Find(call.Arguments.Next());
        var copy = NewRecord.Beside(call, record, call.Arguments.Next());
        call.Arguments.End();
        call.Values.SetText(copy.File, JsonText.Set(call.Values.Text(record.File)!, ["id"], JsonValues.Text(copy.Id)));
        return new CommandResult(true, $"{copy.Name} is a copy of {record.Name}, in {copy.File}.");
    }
}
