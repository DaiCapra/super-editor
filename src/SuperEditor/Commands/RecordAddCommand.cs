using SuperEditor.Files;
using SuperEditor.Forms;

namespace SuperEditor.Commands;

/// <summary>Makes a content record with nothing in it but what its schema asks for.</summary>
public sealed class RecordAddCommand() : EditorCommand(
    "add",
    "<record>",
    "Adds a content record in a file of its own, with a first value for every field that has no default.",
    "add items/pickaxe")
{
    public override CommandResult Run(CommandCall call)
    {
        var record = NewRecord.Next(call);
        call.Arguments.End();
        var fields = FieldStart.Required(RecordValue.SchemaOf(call.Project, record)).Where(field => field.Name != "id").ToList();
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
}
