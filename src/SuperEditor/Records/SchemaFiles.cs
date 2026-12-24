using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;

namespace SuperEditor.Records;

/// <summary>What the file of a schema had when it was read: the schema, or the problem there was with it.</summary>
internal sealed record SchemaFile(string File, FileStamp Stamp, FieldSchema? Schema, Exception? Problem)
{
    /// <summary>Whether this is what reading a file throws when it can't be read or isn't what it should be.</summary>
    public static bool Unreadable(Exception e) => TextFiles.IsFailure(e) || e is JsonException or InvalidOperationException;
}

/// <summary>Reads the schemas of a project's records. Each is the same object until its file changes.</summary>
internal sealed class SchemaFiles(ProjectFolder project)
{
    private readonly Dictionary<string, SchemaFile> _read = new(StringComparer.Ordinal);

    /// <param name="retry">Whether to read one again that couldn't be read, as something else may have had it open.</param>
    public SchemaFile Of(string file, bool retry = false)
    {
        // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
        var stamp = FileStamp.Of(project.FileOf(file));
        if (!_read.TryGetValue(file, out var read) || read.Stamp != stamp || (retry && read.Schema is null))
        {
            read = Read(file, stamp);
            _read[file] = read;
        }

        return read;
    }

    private SchemaFile Read(string file, FileStamp stamp)
    {
        try
        {
            return new SchemaFile(file, stamp, FieldSchema.Read(TextFiles.Read(project.FileOf(file))), null);
        }
        catch (Exception e) when (SchemaFile.Unreadable(e))
        {
            return new SchemaFile(file, stamp, null, e);
        }
    }
}
