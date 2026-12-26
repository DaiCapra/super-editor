using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// One line of the journal: a command that was run and what it changed, or an undo or a redo and which command it was
/// of. It holds nothing from a clock or a machine, so the same commands on the same files write the same journal.
/// </summary>
/// <param name="Number">Its place in the history, counted from 1.</param>
/// <param name="Author">Who ran it, a person or an agent.</param>
/// <param name="Command">The command as it was written.</param>
public sealed record JournalEntry(int Number, string Author, string Command)
{
    /// <summary>What the command changed, in the order it did. Null for an undo and a redo.</summary>
    public IReadOnlyList<ValueChange>? Changes { get; init; }

    /// <summary>The entity the command gave another path, for an undo to say it has its old one again. Null when it did none.</summary>
    public EntityMove? Moved { get; init; }

    /// <summary>The number of the command this took back.</summary>
    public int? Undoes { get; init; }

    /// <summary>The number of the command this did again.</summary>
    public int? Redoes { get; init; }
}

/// <summary>
/// The history of a project's commands as a text file with one entry on each line, oldest first. It outlives the
/// editor, and the running editor and a run with no window both read and write it.
/// </summary>
/// <param name="capacity">How many entries are kept before the oldest are dropped, as every command reads them all.</param>
public sealed class CommandJournal(string file, int capacity = 5000)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>
    /// Every entry, oldest first. A line that can't be read, such as one cut short when the machine went down, is passed
    /// over: undo checks each value in the file before it changes anything, so a missing entry does no harm.
    /// </summary>
    public IReadOnlyList<JournalEntry> Read() =>
        File.Exists(file) ? [.. File.ReadLines(file).Select(Entry).OfType<JournalEntry>()] : [];

    /// <summary>Adds an entry after the ones that were read.</summary>
    public void Add(IReadOnlyList<JournalEntry> entries, JournalEntry entry)
    {
        if (entries.Count >= capacity)
        {
            var kept = entries.Skip(entries.Count - capacity + capacity / 10 + 1).Append(entry);
            TextFiles.Write(file, string.Concat(kept.Select(Line)));
            return;
        }

        using var stream = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        string line = Line(entry);
        if (stream.Length > 0)
        {
            // A line that was cut short is ended first, so it doesn't take this one with it.
            stream.Seek(-1, SeekOrigin.End);
            line = stream.ReadByte() == '\n' ? line : "\n" + line;
        }

        stream.Write(Encoding.UTF8.GetBytes(line));
    }

    /// <summary>Puts an entry in the place of the last one that was read, or only takes that one out for null.</summary>
    public void Replace(IReadOnlyList<JournalEntry> entries, JournalEntry? entry)
    {
        byte[] last = Encoding.UTF8.GetBytes(Line(entries[^1]));
        byte[] now = entry is null ? [] : Encoding.UTF8.GetBytes(Line(entry));
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            byte[] end = new byte[last.Length];
            if (stream.Length >= last.Length)
            {
                stream.Seek(-last.Length, SeekOrigin.End);
                stream.ReadExactly(end);
            }

            if (end.AsSpan().SequenceEqual(last))
            {
                stream.SetLength(stream.Length - last.Length);
                stream.Seek(0, SeekOrigin.End);
                stream.Write(now);
                return;
            }
        }

        // Something that can't be read comes after it, or it was written another way.
        TextFiles.Write(file, string.Concat(entries.SkipLast(1).Concat(entry is null ? [] : [entry]).Select(Line)));
    }

    private static string Line(JournalEntry entry) => JsonSerializer.Serialize(entry, Options) + "\n";

    private static JournalEntry? Entry(string line)
    {
        try
        {
            var entry = JsonSerializer.Deserialize<JournalEntry>(line, Options);
            return entry?.Changes?.Any(change => change is { IsFile: true, Before: null, After: null }) == true ? null : entry;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
