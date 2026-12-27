using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Records;

/// <summary>What a record's file had when it was read.</summary>
/// <param name="Id">What its <c>id</c> says, or null when it can't be read or has none at its top.</param>
/// <param name="Values">What's in it, which is undefined when that can't be shown.</param>
internal sealed record RecordRead(FileStamp Stamp, string? Id, JsonElement Values);

/// <summary>Reads the files of a project's records, each only when it changed since it last was.</summary>
internal sealed class RecordReads
{
    /// <summary>How many changed files are still read one after the other, as threads cost more than that saves.</summary>
    private const int FewFiles = 16;

    /// <summary>What each file had when it was last read, by the file's full path.</summary>
    private readonly Dictionary<string, RecordRead> _known = new(StringComparer.Ordinal);

    /// <summary>What a file has.</summary>
    public RecordRead Of(FileInfo file)
    {
        // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
        var stamp = FileStamp.Of(file);
        return Known(file, stamp) ?? (_known[file.FullName] = Load(file, stamp));
    }

    /// <summary>
    /// Reads the files that changed since they were last read on several threads at once, when there are many, such as
    /// the first time a big catalog is listed. <see cref="Of"/> then finds each as it was just read.
    /// </summary>
    public void Together(FileInfo[] files)
    {
        var changed = files
            .Select(file => (File: file, Stamp: FileStamp.Of(file)))
            .Where(file => Known(file.File, file.Stamp) is null)
            .ToArray();
        if (changed.Length < FewFiles)
        {
            return;
        }

        var read = new RecordRead[changed.Length];
        Parallel.For(0, changed.Length, i => read[i] = Load(changed[i].File, changed[i].Stamp));
        for (int i = 0; i < changed.Length; i++)
        {
            _known[changed[i].File.FullName] = read[i];
        }
    }

    /// <summary>Has a file read again whether it looks changed or not.</summary>
    /// <param name="file">Its full path.</param>
    public void Forget(string file) => _known.Remove(file);

    /// <summary>What a file had when it was last read, or null when it changed since or never was.</summary>
    private RecordRead? Known(FileInfo file, FileStamp stamp) =>
        _known.TryGetValue(file.FullName, out var known) && known.Stamp == stamp ? known : null;

    /// <summary>Reads a file, whatever was known of it. It touches nothing shared, so it can run beside others.</summary>
    private static RecordRead Load(FileInfo file, FileStamp stamp)
    {
        string? id = null;
        JsonElement values = default;
        try
        {
            if (JsonFiles.Parse(TextFiles.Read(file.FullName)) is { ValueKind: JsonValueKind.Object } record
                && record.TryGetProperty("id", out var found)
                && found.ValueKind == JsonValueKind.String
                && found.GetString() is { Length: > 0 } text)
            {
                id = text;
                JsonValues.ReadTexts(record);
                values = record;
            }
        }
        catch (Exception e) when (TextFiles.IsFailure(e))
        {
            // Something else may have had it open, so it's read again the next time.
            stamp = FileStamp.Unread;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Text with an escape in it that spells none, such as "\ud800", is an InvalidOperationException. A record
            // with one still has its id.
        }

        return new RecordRead(stamp, id, values);
    }
}
