using SuperEditor.Records;

namespace SuperEditor.Commands;

/// <summary>Gives a content record another id, in every record that names it too.</summary>
public sealed class RecordRenameCommand : IEditorCommand
{
    public string Name => "rename";

    public string Arguments => "<record> <id>";

    public string Summary => "Gives a content record another id, changes the records that name it, and lists the lines of code and scenes that may still say the old one.";

    public string Example => "rename items/steel-axe great-axe";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var record = call.Records.Find(call.Arguments.Next());
        string id = call.Arguments.Next();
        call.Arguments.End();
        NewRecord.CheckId(id);
        if (id == record.Id)
        {
            return new CommandResult(true, $"{record.Name} is already called that.");
        }

        // The file goes along when it has the record's name. A system that takes Axe for axe has no room for both, so
        // for another case of the same letters it stays.
        string name = Path.GetFileNameWithoutExtension(record.File);
        var renamed = record with { Id = id };
        if (name == record.Id && !id.Equals(record.Id, StringComparison.OrdinalIgnoreCase))
        {
            renamed = NewRecord.Beside(call, record, id);
        }
        else
        {
            NewRecord.CheckFree(call, renamed);
        }

        int changed = RecordReferences.Rename(call, record, id);
        call.Values.Set(record.File, ["id"], JsonValues.Text(id));
        if (renamed.File != record.File)
        {
            string text = call.Values.Text(record.File)!;
            call.Values.SetText(record.File, null);
            call.Values.SetText(renamed.File, text);
        }

        string also = changed == 0 ? "" : $", also in the {(changed == 1 ? "record that names" : $"{changed} records that name")} it";
        var mentions = RecordReferences.Mentions(call.Project, record.Id);
        string lines = mentions.Count == 0 ? "" : $"\nThese lines have \"{record.Id}\" too and weren't changed:\n{string.Join('\n', mentions)}";
        return new CommandResult(true, $"{record.Name} is now {renamed.Name}{also}.{lines}");
    }
}
