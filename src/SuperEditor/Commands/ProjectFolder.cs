using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// The folder of the project whose files commands change. A file in it is named by its path from there with forward
/// slashes, such as <c>content/scenes/crypt.scene</c>, which is the same on every machine.
/// </summary>
public sealed class ProjectFolder(string root)
{
    private static readonly EnumerationOptions AnyCase = new() { MatchCasing = MatchCasing.CaseInsensitive, AttributesToSkip = 0 };

    public string Root { get; } = Path.GetFullPath(root);

    /// <summary>
    /// The project a folder of scenes belongs to: the one whose <c>content/scenes</c> it is. A folder of scenes that's
    /// in no project is its own.
    /// </summary>
    public static ProjectFolder Of(SceneFolder scenes) => new(scenes.Project ?? scenes.Root);

    /// <summary>What a file in the project is called.</summary>
    public string NameOf(string file) => Path.GetRelativePath(Root, file).Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>
    /// What the file or folder of this name is called on disk, which can be in another case, as Windows finds one in any.
    /// The game doesn't, and a project has to open on every machine. It's null when there's none in any case.
    /// </summary>
    public string? Called(string name)
    {
        var called = new List<string>();
        string folder = Root;
        foreach (string part in name.Split('/'))
        {
            // What a search would take for something else is no file's name.
            if (part.Trim('.').Length == 0 || part.IndexOfAny(['*', '?']) >= 0 || !Directory.Exists(folder))
            {
                return null;
            }

            string[] found = [.. Directory.EnumerateFileSystemEntries(folder, part, AnyCase).Select(entry => Path.GetFileName(entry)!)];
            if (found.Length == 0)
            {
                return null;
            }

            called.Add(found.Contains(part) ? part : found[0]);
            folder = Path.Combine(folder, called[^1]);
        }

        return string.Join('/', called);
    }

    /// <summary>The full path of a file called this. A name that leads out of the project is refused.</summary>
    public string FileOf(string name)
    {
        string file = Path.GetFullPath(Path.Combine(Root, name));
        string inside = Path.EndsInDirectorySeparator(Root) ? Root : Root + Path.DirectorySeparatorChar;
        return file.StartsWith(inside, StringComparison.Ordinal) ? file : throw new CommandRefused($"{name} isn't in the project, so it's left alone.");
    }
}
