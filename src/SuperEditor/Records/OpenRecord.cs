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
    private readonly FileStamp _schema;

    /// <param name="last">What was read before, whose schema is used again while its file hasn't changed.</param>
    public OpenRecord(ProjectFolder project, RecordFile record, OpenRecord? last = null)
    {
        _project = project;
        Record = record;

        // The stamps are taken first, so a change during the read shows as a newer stamp and is read again.
        _file = Stamp(record.File);
        _schema = Stamp(record.SchemaFile);
        try
        {
            Values = ReadValues(record.File);
        }
        catch (Exception e) when (Unreadable(e))
        {
            Problem = $"{record.File} can't be read. {Why(e)}";
            return;
        }

        if (last is { Schema: { } known } && last.Record.SchemaFile == record.SchemaFile && last._schema == _schema)
        {
            Schema = known;
            return;
        }

        try
        {
            Schema = FieldSchema.Read(TextFiles.Read(project.FileOf(record.SchemaFile)));
        }
        catch (Exception e) when (Unreadable(e))
        {
            Problem = $"{record.SchemaFile} can't be read, so the record's fields aren't known. {Why(e)}";
        }
    }

    public RecordFile Record { get; }

    /// <summary>What the record's fields can be, or null when that couldn't be read.</summary>
    public FieldSchema? Schema { get; }

    /// <summary>What's in the file, which is an object unless there's a <see cref="Problem"/>.</summary>
    public JsonElement Values { get; }

    /// <summary>Why the record can't be shown, or null when it can.</summary>
    public string? Problem { get; }

    /// <summary>Whether either file changed since it was read.</summary>
    public bool Changed() => Stamp(Record.File) != _file || Stamp(Record.SchemaFile) != _schema;

    private FileStamp Stamp(string file) => FileStamp.Of(_project.FileOf(file));

    private JsonElement ReadValues(string file)
    {
        using var json = JsonDocument.Parse(TextFiles.Read(_project.FileOf(file)), JsonFiles.DocumentOptions);
        if (json.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("A record is an object, written in { }.");
        }

        // Whatever shows a value can count on its text after this.
        JsonValues.ReadTexts(json.RootElement);
        return json.RootElement.Clone();
    }

    private static bool Unreadable(Exception e) => e is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException;

    private static string Why(Exception e) => e switch
    {
        JsonException { LineNumber: { } line } json => $"Line {line + 1}: {JsonFiles.Problem(json)}",
        InvalidOperationException => "It has an escape in it that spells no text, such as \\ud800.",
        _ => e.Message,
    };
}
