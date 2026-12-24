using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Forms;

namespace SuperEditor.Records;

/// <summary>The selected record, for the form that edits it.</summary>
public sealed class RecordSubject(RecordSession records) : IFormSubject
{
    public object? Shown => records.Showing && records.Open is { Problem: null } open ? open.Record : null;

    /// <summary>Always, as the command says it best when the record is gone.</summary>
    public bool Holds(object shown, string path) => true;

    public JsonElement? Value(object shown, string path)
    {
        var value = records.Values((RecordFile)shown);
        foreach (string name in path.Split('.'))
        {
            value = value is { ValueKind: JsonValueKind.Object } holder && holder.TryGetProperty(name, out var inside) ? inside : null;
        }

        return value;
    }

    public string SetCommand(object shown, string path, string json) => RecordValue.SetCommand((RecordFile)shown, path, json);

    public string UnsetCommand(object shown, string path) => RecordValue.UnsetCommand((RecordFile)shown, path);

    public void Reload() => records.Reload();

    public IReadOnlyList<string> Names(FieldSchema schema) => records.Names(schema);
}
