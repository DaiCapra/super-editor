using System.Text.Json.Serialization;

namespace SuperEditor.Files;

/// <summary>The comments that are written for one key of a JSON text, which go where it goes.</summary>
/// <param name="Above">The ones on the lines right above it, or in front of it on its own.</param>
/// <param name="Beside">What follows its value on the same line, or null when nothing does.</param>
public sealed record JsonNotes(IReadOnlyList<string> Above, string? Beside = null)
{
    public static JsonNotes None { get; } = new([]);

    [JsonIgnore]
    public bool IsEmpty => Above.Count == 0 && Beside is null;
}

/// <summary>
/// What went from a text with a key and its value, and where from, so that they can be put back to the character.
/// </summary>
/// <param name="Lead">What stands between where the value before it ends and where it was.</param>
/// <param name="Front">What went in front of its value: its indentation, its comments and the key.</param>
/// <param name="Back">What went after its value: its comma, its comments and the line break.</param>
/// <param name="Comma">
/// How far into <paramref name="Lead"/> a comma went too, as the key before it became the last. Null when none did.
/// </param>
public sealed record JsonCut(string Lead, string Front, string Back, int? Comma = null);

/// <summary>
/// What stood in the place a key was added to, for when taking the key out leaves something else there, such as a brace
/// on another line.
/// </summary>
/// <param name="Before">What stood there before the key was added.</param>
/// <param name="Left">What stands there when the key is taken out again.</param>
public sealed record JsonRoom(string Before, string Left);
