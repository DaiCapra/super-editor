using SuperEditor.Files;
using SuperEditor.Forms;

namespace SuperEditor.Commands;

/// <summary>What the commands on content records do. <see cref="CommandList"/> says how each is written.</summary>
internal static class RecordCommands
{
    /// <summary>Sets a field of a content record, or one inside another, in the file of the record or of each of several.</summary>
    public static CommandResult Set(CommandCall call)
    {
        var values = RecordValue.Next(call);
        string json = call.Arguments.Json();
        int changed = values.Count(value => value.Set(json));
        string name = values[0].Name;
        return new CommandResult(true, values.Count == 1
            ? changed == 1 ? $"{name} is {json}." : $"{name} is already {json}."
            : $"{values[0].Field} is {json} in {values.Count} records{(changed == values.Count ? "" : $", {values.Count - changed} of which had that already")}.");
    }

    /// <summary>Takes a field out of a content record's file, or one inside another, so that its default holds again.</summary>
    public static CommandResult Unset(CommandCall call)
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

    /// <summary>Makes a content record with nothing in it but what its schema asks for.</summary>
    public static CommandResult Add(CommandCall call)
    {
        var record = NewRecord.Next(call);
        call.Arguments.End();
        var fields = FieldStart.Required(RecordValue.SchemaOf(call.Records, record)).Where(field => field.Name != "id").ToList();
        string[] missing = [.. fields.Where(field => field.Json is null).Select(field => field.Name)];
        string[] lines =
        [
            $"\"$schema\": {JsonValues.Text(string.Concat(Enumerable.Repeat("../", record.Catalog.Split('/').Length)) + record.SchemaFile["content/".Length..])}",
            $"\"id\": {JsonValues.Text(record.Id)}",
            .. fields.Where(field => field.Json is not null).Select(field => $"{JsonValues.Text(field.Name)}: {field.Json}"),
        ];

        call.Values.SetText(record.File, $"{{\n  {string.Join(",\n  ", lines)}\n}}\n");
        return new CommandResult(true, $"{record.Name} is in {record.File}.{(missing.Length == 0 ? "" : $" It still needs {Wording.Listed(missing)}.")}");
    }

    /// <summary>Copies a content record, comments and all, to one with another id in the same catalog.</summary>
    public static CommandResult Copy(CommandCall call)
    {
        var record = call.Records.Find(call.Arguments.Next());
        var copy = NewRecord.Beside(call, record, call.Arguments.Next());
        call.Arguments.End();
        call.Values.SetText(copy.File, JsonText.Set(call.Values.Text(record.File)!, ["id"], JsonValues.Text(copy.Id)));
        return new CommandResult(true, $"{copy.Name} is a copy of {record.Name}, in {copy.File}.");
    }

    /// <summary>Gives a content record another id, in every record that names it too.</summary>
    public static CommandResult Rename(CommandCall call)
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
        bool along = Path.GetFileNameWithoutExtension(record.File) == record.Id && !id.Equals(record.Id, StringComparison.OrdinalIgnoreCase);
        var renamed = along ? NewRecord.Beside(call, record, id) : NewRecord.Free(call, record with { Id = id });
        int changed = RecordReferences.Rename(call, record, id);
        call.Values.Set(record.File, ["id"], JsonValues.Text(id));
        if (along)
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

    /// <summary>Deletes the files of content records that no other record names.</summary>
    public static CommandResult Remove(CommandCall call)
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
