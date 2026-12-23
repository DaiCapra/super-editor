using SuperEditor.Commands;

namespace SuperEditor.Palette;

/// <summary>Finds commands by a few letters of what a person types.</summary>
public static class CommandSearch
{
    /// <summary>The commands that fit <paramref name="query"/>, the best first. A query with no words finds them all, in their own order.</summary>
    public static IReadOnlyList<IEditorCommand> Find(IReadOnlyList<IEditorCommand> commands, string query)
    {
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return commands;
        }

        return
        [
            .. from command in commands
               let rank = Rank(command, words)
               where rank is not null
               orderby rank
               select command,
        ];
    }

    /// <summary>
    /// How well a command fits, where 0 is the best, or null when it doesn't. What it's called counts for more than what
    /// it does, so a command someone knows the name of isn't lost among the ones that only mention it.
    /// </summary>
    private static int? Rank(IEditorCommand command, string[] words) =>
        command.Name.StartsWith(string.Join(' ', words), StringComparison.OrdinalIgnoreCase) ? 0
        : words.All(word => StartsAWord(command.Name, word)) ? 1
        : words.All(word => Holds(command.Name, word)) ? 2
        : HasInOrder(command.Name, string.Concat(words)) ? 3
        : words.All(word => Holds(command.Name, word) || Holds(command.Arguments, word) || Holds(command.Summary, word)) ? 4
        : null;

    private static bool StartsAWord(string name, string start) =>
        name.Split(' ').Any(word => word.StartsWith(start, StringComparison.OrdinalIgnoreCase));

    private static bool Holds(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the letters are all in the name in this order, with anything between them, as <c>sst</c> is in <c>scene set</c>.</summary>
    private static bool HasInOrder(string name, string letters)
    {
        int found = 0;
        foreach (char letter in name)
        {
            if (found < letters.Length && char.ToUpperInvariant(letter) == char.ToUpperInvariant(letters[found]))
            {
                found++;
            }
        }

        return found == letters.Length;
    }
}
