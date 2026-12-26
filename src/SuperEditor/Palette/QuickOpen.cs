using SuperEditor.Browser;

namespace SuperEditor.Palette;

/// <summary>Finds the project's files and records by part of their name, for the command palette to open.</summary>
/// <param name="tabs">What the window shows, for a file to come in place of the records or the running game.</param>
public sealed class QuickOpen(ContentBrowser files, SideTabs tabs)
{
    private Task<IReadOnlyList<FileMatch>> _files = Task.FromResult<IReadOnlyList<FileMatch>>([]);

    /// <summary>Whether a project is open, which can have files to find.</summary>
    public bool HasProject => files.HasProject;

    /// <summary>
    /// Reads which files there are now, for every search until the next look. That's done beside everything else, so the
    /// palette opens at once, and only a letter typed before it's done has to wait for it.
    /// </summary>
    public void Look() => _files = Task.Run(Read);

    /// <summary>
    /// Every file, in the order that ones which fit equally well are listed in: first what's edited here, and then the
    /// one with the shorter name, as more of that was typed.
    /// </summary>
    private IReadOnlyList<FileMatch> Read() =>
    [
        .. files.All()
            .Select(item => new FileMatch(item))
            .OrderByDescending(file => file.IsEdited)
            .ThenBy(file => file.Name.Length)
            .ThenBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(file => file.Item.Path, StringComparer.Ordinal),
    ];

    /// <summary>The files that fit these words, each with how well it does.</summary>
    internal IEnumerable<(int Rank, PaletteMatch Match)> Find(string[] words)
    {
        foreach (var file in _files.GetAwaiter().GetResult())
        {
            if (file.Rank(words) is { } rank)
            {
                yield return (rank, file);
            }
        }
    }

    /// <summary>Opens a scene or a record where it's edited, and shows any other file in the Files tab.</summary>
    public void Open(FileMatch file)
    {
        tabs.Show();
        if (file.IsEdited)
        {
            files.Open(file.Item);
        }
        else
        {
            files.Reveal(file.Item.Path);
        }
    }
}
