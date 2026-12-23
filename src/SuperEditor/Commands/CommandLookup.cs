namespace SuperEditor.Commands;

/// <summary>Finds the command a line of text starts with the name of, for whatever runs a line or helps someone write one.</summary>
public static class CommandLookup
{
    /// <summary>
    /// The command <paramref name="line"/> starts with the whole name of, and what comes after the name, or null when it
    /// starts with none. A name of two words is looked for before one of a single word.
    /// </summary>
    public static (IEditorCommand Command, string After)? Named(IReadOnlyList<IEditorCommand> commands, string line)
    {
        var (first, afterFirst) = Word(line.TrimStart());
        var (second, afterSecond) = Word(afterFirst);
        if (commands.FirstOrDefault(command => command.Name == $"{first} {second}") is { } two)
        {
            return (two, afterSecond);
        }

        if (commands.FirstOrDefault(command => command.Name == first) is { } one)
        {
            return (one, afterFirst);
        }

        return null;
    }

    private static (string Word, string After) Word(string text)
    {
        int end = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        return (text[..end], text[end..].TrimStart());
    }
}
