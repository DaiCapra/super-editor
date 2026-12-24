using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;

namespace SuperEditor.Records;

/// <summary>
/// What a record's file and its schema held at one moment. They're read again by making another of these, when
/// <see cref="Changed"/> says there's something new to read.
/// </summary>
public sealed class OpenRecord
{
    private readonly ProjectFolder _project;
    private readonly FileStamp _file;
    private readonly SchemaFile _schema;

    internal OpenRecord(ProjectFolder project, RecordFile record, SchemaFile schema)
    {
        _project = project;
        _schema = schema;
        Record = record;

        // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
        _file = Stamp(record.File);
        try
        {
            Values = ReadValues(record.File);
        }
        catch (Exception e) when (SchemaFile.Unreadable(e))
        {
            Problem = $"{record.File} can't be read. {Why(e)}";
            return;
        }

        if (schema.Problem is { } problem)
        {
            Problem = $"{record.SchemaFile} can't be read, so the record's fields aren't known. {Why(problem)}";
        }
    }

    public RecordFile Record { get; }

    /// <summary>What the record's fields can be, or null when that couldn't be read.</summary>
    public FieldSchema? Schema => _schema.Schema;

    /// <summary>What's in the file, which is an object unless there's a <see cref="Problem"/>.</summary>
    public JsonElement Values { get; }

    /// <summary>Why the record can't be shown, or null when it can.</summary>
    public string? Problem { get; }

    /// <summary>Whether either file changed since it was read.</summary>
    public bool Changed() => Stamp(Record.File) != _file || Stamp(Record.SchemaFile) != _schema.Stamp;

    private FileStamp Stamp(string file) => FileStamp.Of(_project.FileOf(file));

    private JsonElement ReadValues(string file)
    {
        var values = JsonFiles.Parse(TextFiles.Read(_project.FileOf(file)));
        if (values.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("A record is an object, written in { }.");
        }

        // Whatever shows a value can count on its text after this.
        JsonValues.ReadTexts(values);
        return values;
    }

    private static string Why(Exception e) => e switch
    {
        JsonException { LineNumber: { } line } json => $"Line {line + 1}: {JsonFiles.Problem(json)}",
        InvalidOperationException => "It has an escape in it that spells no text, such as \\ud800.",
        _ => e.Message,
    };
}
