namespace SuperEditor.Commands;

/// <summary>Deletes the files of content records that no other record names.</summary>
public sealed class RecordRemoveCommand : IEditorCommand
{
    public string Name => "remove";

    public string Arguments => "<record>";

    public string Summary => "Deletes a content record's file, unless another record names it. Several records are written as a list, as for set.";

    public string Example => "remove items/bread";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var records = call.Records.FindAll(call.Arguments.NextNames());
        call.Arguments.End();
        var gone = records.Select(record => record.File).ToHashSet(StringComparer.Ordinal);
        foreach (var catalog in records.GroupBy(record => record.Catalog))
        {
            var ids = catalog.Select(record => record.Id).ToHashSet(StringComparer.Ordinal);
            var uses = RecordReferences.To(call, catalog.Key, ids).Where(use => !gone.Contains(use.Record.File)).ToList();
            if (uses.Count > 0)
            {
                var first = uses[0];
                string more = uses.Count == 1 ? "" : $", and so is one by {Wording.Listed([.. uses.Skip(1).Select(use => use.Record.Name).Distinct()])}";
                throw new CommandRefused($"{catalog.Key}/{first.Id} is named by {first.Record.Name}, in {first.Field}{more}. Change that first.");
            }
        }

        foreach (string file in gone)
        {
            call.Values.SetText(file, null);
        }

        return new CommandResult(true, records.Count == 1 ? $"{records[0].Name} is gone, with {records[0].File}." : $"{records.Count} records are gone, with their files.");
    }
}
