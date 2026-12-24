using SuperEditor.Forms;

namespace SuperEditor.Commands;

/// <summary>Makes a content record with nothing in it but what its schema asks for.</summary>
public sealed class RecordAddCommand : IEditorCommand
{
    public string Name => "add";

    public string Arguments => "<record>";

    public string Summary => "Adds a content record in a file of its own, with a first value for every field that has no default.";

    public string Example => "add items/pickaxe";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var record = NewRecord.Next(call);
        call.Arguments.End();
        var schema = RecordValue.SchemaOf(call.Project, record);
        List<string> lines =
        [
            $"\"$schema\": {JsonValues.Text(string.Concat(Enumerable.Repeat("../", record.Catalog.Split('/').Length)) + record.SchemaFile["content/".Length..])}",
            $"\"id\": {JsonValues.Text(record.Id)}",
        ];
        var missing = new List<string>();
        foreach (string name in schema.Names.Where(name => name != "id" && schema.Requires(name)))
        {
            var field = schema.Field(name)!;
            if ((field.AllowsNull ? "null" : FieldStart.Of(field)) is { } value)
            {
                lines.Add($"{JsonValues.Text(name)}: {value}");
            }
            else
            {
                missing.Add(name);
            }
        }

        call.Values.SetText(record.File, $"{{\n  {string.Join(",\n  ", lines)}\n}}\n");
        return new CommandResult(true, $"{record.Name} is in {record.File}.{(missing.Count == 0 ? "" : $" It still needs {Wording.Listed(missing)}.")}");
    }
}
