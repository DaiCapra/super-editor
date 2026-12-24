using SuperEditor.Records;

namespace SuperEditor.Commands;

/// <summary>Checks the names of records that aren't there yet, and says which files they go in.</summary>
internal static class NewRecord
{
    /// <summary>What Windows keeps for devices, with any extension. A project has to open on every machine.</summary>
    private static readonly string[] Devices =
        ["con", "prn", "aux", "nul", .. Enumerable.Range(1, 9).SelectMany(i => new[] { $"com{i}", $"lpt{i}" })];

    /// <summary>What can't be in a file's name on one system or another.</summary>
    private const string NotInFiles = "/\\:*?\"<>|";

    /// <summary>Takes the argument that names a new record by its catalog and its id, such as <c>items/pickaxe</c>.</summary>
    public static RecordFile Next(CommandCall call)
    {
        var (catalog, id, schema) = call.Records.Place(call.Arguments.Next());
        return Checked(call, new RecordFile(catalog, id, $"content/{catalog}/{id}.json", schema));
    }

    /// <summary>A new record in the same catalog and folder as one that's there.</summary>
    public static RecordFile Beside(CommandCall call, RecordFile record, string id) =>
        Checked(call, record with { Id = id, File = $"{record.File[..record.File.LastIndexOf('/')]}/{id}.json" });

    /// <summary>Refuses an id that can't be a file's name.</summary>
    public static void CheckId(string id)
    {
        if (id.Length == 0 || id != id.Trim() || id[0] == '.' || id[^1] == '.' || id.Any(c => char.IsControl(c) || NotInFiles.Contains(c))
            || id == "cook" || id.EndsWith(".cook", StringComparison.Ordinal)
            || Devices.Contains(id.Split('.')[0], StringComparer.OrdinalIgnoreCase))
        {
            throw new CommandRefused($"{CommandArguments.Written(id)} can't be an id, as the record's file is called that too. Use letters, numbers and dashes, such as steel-axe.");
        }
    }

    /// <summary>Refuses an id that another record of the catalog has.</summary>
    public static void CheckFree(CommandCall call, RecordFile record)
    {
        if (call.Records.Records(record.Catalog).FirstOrDefault(listed => listed.Readable && listed.Record.Id == record.Id) is { } taken)
        {
            throw new CommandRefused($"There's a {record.Name} already, in {taken.Record.File}.");
        }
    }

    private static RecordFile Checked(CommandCall call, RecordFile record)
    {
        CheckId(record.Id);
        CheckFree(call, record);
        return call.Values.Text(record.File) is null ? record : throw new CommandRefused($"{record.File} is there already, with something else in it.");
    }
}
