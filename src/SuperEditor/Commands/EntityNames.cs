namespace SuperEditor.Commands;

/// <summary>The order entities are added to a file in.</summary>
public static class EntityNames
{
    /// <summary>
    /// Compares two names, with a number in one counted as a number, so <c>tree-2</c> comes before <c>tree-10</c>. It
    /// goes by nothing of the machine's, not even how its system sorts words, as the same command has to write the same
    /// file on every one.
    /// </summary>
    public static int Compare(string one, string other)
    {
        int i = 0;
        int j = 0;
        while (i < one.Length && j < other.Length)
        {
            string first = Part(one, ref i);
            string second = Part(other, ref j);
            int order = char.IsAsciiDigit(first[0]) && char.IsAsciiDigit(second[0]) ? Numbers(first, second) : string.CompareOrdinal(first, second);
            if (order != 0)
            {
                return order;
            }
        }

        int left = (one.Length - i).CompareTo(other.Length - j);
        return left != 0 ? left : string.CompareOrdinal(one, other);
    }

    /// <summary>The number that starts here, or the one character when none does.</summary>
    private static string Part(string name, ref int at)
    {
        int start = at++;
        while (char.IsAsciiDigit(name[start]) && at < name.Length && char.IsAsciiDigit(name[at]))
        {
            at++;
        }

        return name[start..at];
    }

    /// <summary>Compares numbers of any length. Zeros in front don't count.</summary>
    private static int Numbers(string one, string other)
    {
        string first = one.TrimStart('0');
        string second = other.TrimStart('0');
        return first.Length != second.Length ? first.Length.CompareTo(second.Length) : string.CompareOrdinal(first, second);
    }
}
