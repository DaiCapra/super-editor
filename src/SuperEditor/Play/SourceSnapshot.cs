using SuperEditor.Files;

namespace SuperEditor.Play;

/// <summary>
/// Every file a game is built from, each with the time and size it had. A build that succeeds leaves the one it was made
/// from beside the game, and what's other than that by the next Play is all that has to be built then.
/// </summary>
/// <param name="files">What tells one version of a file from another, by the file's path from the project's root.</param>
public sealed class SourceSnapshot(IReadOnlyDictionary<string, string> files)
{
    /// <summary>What comes between a file's path and the rest of its line. No path has one.</summary>
    private const char Separator = '|';

    /// <summary>What tells one version of a file from another, by the file's path.</summary>
    public IReadOnlyDictionary<string, string> Files => files;

    /// <summary>Everything the profile says the game is built from, as it is now. No file is opened for it.</summary>
    public static SourceSnapshot Of(GameProfile profile) => new(SourceStamp.Files(profile));

    /// <summary>The one a build left in a file, or null when there's none that can be read.</summary>
    public static SourceSnapshot? Read(string file)
    {
        string[]? lines = null;
        TextFiles.Try(() => lines = File.ReadAllLines(file));
        if (lines is null)
        {
            return null;
        }

        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in lines)
        {
            int end = line.IndexOf(Separator);
            if (end < 0)
            {
                return null;
            }

            files[line[..end]] = line[(end + 1)..];
        }

        return new SourceSnapshot(files);
    }

    public void Write(string file)
    {
        // Without it everything is built once more, which is slower and no worse.
        TextFiles.Try(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllLines(file, files.Select(entry => $"{entry.Key}{Separator}{entry.Value}").Order(StringComparer.Ordinal));
        });
    }

    /// <summary>The paths of the files that are other than they were in an earlier one, or that came or went since.</summary>
    public IReadOnlyList<string> Since(SourceSnapshot earlier) =>
    [
        .. files.Where(file => earlier.Files.GetValueOrDefault(file.Key) != file.Value).Select(file => file.Key),
        .. earlier.Files.Keys.Where(name => !files.ContainsKey(name)),
    ];
}
