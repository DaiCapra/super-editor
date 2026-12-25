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
        for (int words = 2; words > 0; words--)
        {
            // The last part is all that comes after the words, with the spaces in it.
            string[] parts = line.Split((char[]?)null, words + 1, StringSplitOptions.RemoveEmptyEntries);
            string name = string.Join(' ', parts.Take(words));
            if (commands.FirstOrDefault(command => command.Name == name) is { } found)
            {
                return (found, parts.ElementAtOrDefault(words) ?? "");
            }
        }

        return null;
    }
}
