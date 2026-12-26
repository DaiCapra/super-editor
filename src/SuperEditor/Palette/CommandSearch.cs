using SuperEditor.Commands;

namespace SuperEditor.Palette;

/// <summary>Finds commands by a few letters of what a person types, and the project's files along with them.</summary>
public static class CommandSearch
{
    /// <summary>
    /// The commands and the files that fit <paramref name="query"/>, the best first. Of a command and a file that fit
    /// equally well the command is first. A query with no words finds every command, in their own order, and no files.
    /// </summary>
    public static IReadOnlyList<PaletteMatch> Find(IReadOnlyList<EditorCommand> commands, string query, QuickOpen? files = null)
    {
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return [.. commands.Select(command => new CommandMatch(command))];
        }

        var found = from command in commands
                    let rank = Rank(command, words)
                    where rank is not null
                    select (Rank: rank.Value, Match: (PaletteMatch)new CommandMatch(command));
        return [.. found.Concat(files?.Find(words) ?? []).OrderBy(fits => fits.Rank).Select(fits => fits.Match)];
    }

    /// <summary>
    /// How well a command fits, as <see cref="NameSearch"/> counts, or null when it doesn't. What it's called counts for
    /// more than what it does, so a command someone knows the name of isn't lost among the ones that only mention it.
    /// </summary>
    private static int? Rank(EditorCommand command, string[] words) =>
        NameSearch.Rank(command.Name, command.Name, words)
        ?? (words.All(word => NameSearch.Holds(command.Name, word) || NameSearch.Holds(command.Arguments, word) || NameSearch.Holds(command.Summary, word))
            ? NameSearch.Elsewhere
            : null);
}
