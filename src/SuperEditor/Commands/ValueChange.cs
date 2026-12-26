using System.Text.Json.Serialization;
using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>One value or file a command changed: enough to take the change back or make it again without knowing the command.</summary>
/// <param name="File">The file's path from the project's folder, with forward slashes.</param>
/// <param name="Path">The keys that lead to the value from the top of the file.</param>
/// <param name="Before">The value as the file wrote it before, or null when there was none.</param>
/// <param name="After">The value as the file writes it now, or null when it was removed.</param>
/// <param name="Next">The key after a value that was added or removed, so it comes back in the same place. Null when it's last.</param>
public sealed record ValueChange(string File, IReadOnlyList<string> Path, string? Before = null, string? After = null, string? Next = null)
{
    /// <summary>Whether it's a whole file that came, went or got another text. Its path has no keys then.</summary>
    [JsonIgnore]
    public bool IsFile => Path.Count == 0 && MovedTo is null;

    /// <summary>
    /// The path from the project's folder that a whole file has now, when that's what changed. The path has no keys and the
    /// other values are null then. What was in the file isn't noted: moving it back keeps whatever is.
    /// </summary>
    public string? MovedTo { get; init; }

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
