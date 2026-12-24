using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Forms;

namespace SuperEditor.Records;

/// <summary>The selected record, or several as one, for the form that edits them. It's a <see cref="RecordFile"/> or a <see cref="RecordGroup"/>.</summary>
public sealed class RecordSubject(RecordSession records) : IFormSubject
{
    private RecordGroup _group = new([]);

    public object? Shown
    {
        get
        {
            if (!records.Showing)
            {
                return null;
            }

            if (records.Group.Count < 2)
            {
                return records.Open is { Problem: null } open ? open.Record : null;
            }

            if (!ReferenceEquals(_group.Records, records.Group))
            {
                _group = new RecordGroup(records.Group);
            }

            return records.Common(_group) is null ? null : _group;
        }
    }

    public string Kind => records.Open?.Record.SchemaFile ?? (records.Group.Count > 0 ? records.Group[0].SchemaFile : "");

    /// <summary>Always, as the command says it best when the record is gone.</summary>
    public bool Holds(object shown, string path) => true;

    public bool Mixed(object shown, string path) => shown is RecordGroup group && records.Common(group)?.Mixed.Contains(path) == true;

    public JsonElement? Value(object shown, string path)
    {
        var value = shown is RecordGroup group ? records.Common(group)?.Values : records.Values((RecordFile)shown);
        foreach (string name in path.Split('.'))
        {
            value = value is { ValueKind: JsonValueKind.Object } holder && holder.TryGetProperty(name, out var inside) ? inside : null;
        }

        return value;
    }

    public string SetCommand(object shown, string path, string json) => RecordValue.SetCommand(Of(shown), path, json);

    public string UnsetCommand(object shown, string path) => RecordValue.UnsetCommand(Of(shown), path);

    public void Reload() => records.Reload();

    public IReadOnlyList<string> Names(FieldSchema schema) => records.Names(schema);

    public int References => records.ListRevision;

    public ReferredRecord? Referred(FieldSchema schema, string id) => records.Referred(schema, id);

    public int Users(ReferredRecord record) => records.Users(record.Record);

    private static IReadOnlyList<RecordFile> Of(object shown) => shown is RecordGroup group ? group.Records : [(RecordFile)shown];
}
