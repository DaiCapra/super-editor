using System.Text.Json;
using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Forms;

namespace SuperEditor.Records;

/// <summary>The selected record, or several as one, for the form that edits them. It's a <see cref="RecordFile"/> or a <see cref="RecordGroup"/>.</summary>
/// <param name="check">What was found wrong with the records, or null for nothing.</param>
public sealed class RecordSubject(RecordSession records, ContentCheck? check = null) : IFormSubject
{
    public object? Shown => records switch
    {
        { Showing: false } => null,
        { Group.Count: > 1 } => new RecordGroup(records.Group) is var group && records.Common(group) is not null ? group : null,
        _ => records.Open is { Problem: null } open ? open.Record : null,
    };

    public string Kind => records.Open?.Record.SchemaFile ?? "";

    /// <summary>Always, as the command says it best when the record is gone.</summary>
    public bool Holds(object shown, string path) => true;

    public bool Mixed(object shown, string path) => shown is RecordGroup group && records.Common(group)?.Mixed.Contains(path) == true;

    public IEnumerable<(string Path, string Text)> Problems => check is not null && records.Group.Count < 2 && records.Open is { } open
        ? check.Of(open.Record.File).Where(problem => problem.Field is not null).Select(problem => (problem.Field!, problem.Text))
        : [];

    public JsonElement? Value(object shown, string path) => At(shown is RecordGroup group ? records.Common(group)?.Values : records.Values((RecordFile)shown), path);

    /// <summary>What's at a path in a record's values, such as <c>healing.amount</c>, or null when nothing is.</summary>
    internal static JsonElement? At(JsonElement? values, string path) => path.Split('.')
        .Aggregate(values, (holder, name) => holder is { ValueKind: JsonValueKind.Object } known && known.TryGetProperty(name, out var inside) ? inside : null);

    public string SetCommand(object shown, string path, string json) => RecordValue.SetCommand(Of(shown), path, json);

    public string UnsetCommand(object shown, string path) => RecordValue.UnsetCommand(Of(shown), path);

    public void Reload() => records.Reload();

    public IReadOnlyList<string> Names(FieldSchema schema) => records.Names(schema);

    public int References => records.ListRevision;

    public ReferredRecord? Referred(FieldSchema schema, string id) => records.Referred(schema, id);

    public int Users(ReferredRecord record) => records.Users(record.Record);

    private static IReadOnlyList<RecordFile> Of(object shown) => shown is RecordGroup group ? group.Records : [(RecordFile)shown];
}
