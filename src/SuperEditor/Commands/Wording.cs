namespace SuperEditor.Commands;

/// <summary>How the commands' answers put things into words.</summary>
internal static class Wording
{
    /// <summary>How many names a sentence has at most.</summary>
    private const int Most = 12;

    /// <summary>Names in a sentence in ordinal order, such as <c>door, floor and lever</c>, and only the first of very many.</summary>
    public static string Sorted(IEnumerable<string> names) => Listed([.. names.Order(StringComparer.Ordinal)]);

    /// <summary>Names in a sentence as they come, and only the first of very many.</summary>
    public static string Listed(IReadOnlyList<string> names)
    {
        if (names.Count > Most)
        {
            return $"{string.Join(", ", names.Take(Most))} and {names.Count - Most} more";
        }

        return names.Count == 1 ? names[0] : $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}";
    }

    /// <summary>Lines under a heading, to go after the first line of an answer, or nothing when there are none.</summary>
    public static string Lines(string heading, IReadOnlyList<string> lines) => lines.Count == 0 ? "" : $"\n{heading}\n{string.Join('\n', lines)}";
}
