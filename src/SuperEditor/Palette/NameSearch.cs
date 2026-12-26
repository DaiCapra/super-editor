namespace SuperEditor.Palette;

/// <summary>Says how well a name fits what a person types, in the same way for commands and for files, so that both go in one list.</summary>
internal static class NameSearch
{
    /// <summary>How well something fits when what's typed isn't in its name, but in what else is known of it.</summary>
    public const int Elsewhere = 5;

    /// <summary>How well a name fits these words, where 0 is the best, or null when it doesn't.</summary>
    /// <param name="bare">The name without a file's extension, which is as good as the whole name.</param>
    public static int? Rank(string name, string bare, string[] words)
    {
        string typed = string.Join(' ', words);
        return name.Equals(typed, StringComparison.OrdinalIgnoreCase) || bare.Equals(typed, StringComparison.OrdinalIgnoreCase) ? 0
            : name.StartsWith(typed, StringComparison.OrdinalIgnoreCase) ? 1
            : words.All(word => StartsAWord(name, word)) ? 2
            : words.All(word => Holds(name, word)) ? 3
            : HasInOrder(bare, string.Concat(words)) ? 4
            : null;
    }

    public static bool Holds(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether one of the name's words starts like this. Anything but a letter or a digit ends a word, as in <c>steel-axe</c>.</summary>
    private static bool StartsAWord(string name, string start)
    {
        int at = name.IndexOf(start, StringComparison.OrdinalIgnoreCase);
        while (at > 0 && char.IsLetterOrDigit(name[at - 1]))
        {
            at = name.IndexOf(start, at + 1, StringComparison.OrdinalIgnoreCase);
        }

        return at >= 0;
    }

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
