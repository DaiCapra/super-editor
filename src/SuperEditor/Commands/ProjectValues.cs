using System.Text.Json.Serialization;
using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>
/// The values in a project's files, as a command reads and changes them. A file is named by its path from the project's
/// folder with forward slashes, and a value by the keys that lead to it from the top of the file.
/// </summary>
public interface IProjectValues
{
    /// <summary>The value as its file writes it, or null when there's none.</summary>
    string? Get(string file, IReadOnlyList<string> path);

    /// <summary>
    /// Sets a value, and says whether that changed anything: it doesn't when the value is the same already, compared as
    /// JSON. Objects that are missing on the way are made.
    /// </summary>
    /// <param name="order">The order of the keys of the object that gets a new key, which says where among them it goes.</param>
    /// <param name="notes">The comments that go with a new key.</param>
    bool Set(string file, IReadOnlyList<string> path, string json, IReadOnlyList<string>? order = null, JsonNotes? notes = null);

    /// <summary>
    /// Removes a value and its key, and says whether it was there. With <paramref name="above"/> the comments on the
    /// lines right above it go too, as they're about something that's gone.
    /// </summary>
    bool Remove(string file, IReadOnlyList<string> path, bool above = false);

    /// <summary>Calls the key of a value that's there something else. The value stays as and where it is.</summary>
    void Rename(string file, IReadOnlyList<string> path, string key);

    /// <summary>The comments written for a value that's there, which go along when it's moved.</summary>
    JsonNotes Notes(string file, IReadOnlyList<string> path);

    /// <summary>A whole file's text, or null when there's no such file.</summary>
    string? Text(string file);

    /// <summary>Makes a file with this text, or gives one that's there this text, or takes it away for null.</summary>
    void SetText(string file, string? text);

    /// <summary>Puts a value that a change removed back where it was.</summary>
    void PutBack(ValueChange removed);

    /// <summary>Takes a value that a change added out again.</summary>
    void TakeOut(ValueChange added);
}

/// <summary>One value a command changed: enough to take the change back or make it again without knowing the command.</summary>
/// <param name="File">The file's path from the project's folder, with forward slashes.</param>
/// <param name="Path">The keys that lead to the value from the top of the file.</param>
/// <param name="Before">The value as the file wrote it before, or null when there was none.</param>
/// <param name="After">The value as the file writes it now, or null when it was removed.</param>
/// <param name="Next">The key after a value that was added or removed, so it comes back in the same place. Null when it's last.</param>
public sealed record ValueChange(string File, IReadOnlyList<string> Path, string? Before = null, string? After = null, string? Next = null)
{
    /// <summary>Whether it's a whole file that came, went or got another text. Its path has no keys then.</summary>
    [JsonIgnore]
    public bool IsFile => Path.Count == 0;

    /// <summary>What the last key of the path is called now, when that's all that changed. The other values are null then.</summary>
    public string? Renamed { get; init; }

    /// <summary>The comments that came or went with the value. Null when there were none.</summary>
    public JsonNotes? Notes { get; init; }

    /// <summary>What went with a value that was removed, when putting the value back takes more than setting it again.</summary>
    public JsonCut? Cut { get; init; }

    /// <summary>What stood in the place of a value that was added, when taking it out again takes more than removing it.</summary>
    public JsonRoom? Room { get; init; }

    /// <summary>Whether comments on the lines above the value came or went with it.</summary>
    [JsonIgnore]
    public bool Above => Notes is { Above.Count: > 0 };

    /// <summary>The order of the keys that puts the value in its place again.</summary>
    [JsonIgnore]
    public IReadOnlyList<string>? Order => Next is null ? null : [Path[^1], Next];
}
