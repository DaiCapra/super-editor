using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// The folder of the project whose files commands change. A file in it is named by its path from there with forward
/// slashes, such as <c>content/scenes/crypt.json</c>, which is the same on every machine.
/// </summary>
public sealed class ProjectFolder(string root)
{
    public string Root { get; } = Path.GetFullPath(root);

    /// <summary>
    /// The project a folder of scenes belongs to: the one whose <c>content/scenes</c> it is. A folder of scenes that's
    /// in no project is its own.
    /// </summary>
    public static ProjectFolder Of(SceneFolder scenes) => new(scenes.Project ?? scenes.Root);

    /// <summary>What a file in the project is called.</summary>
    public string NameOf(string file) => Path.GetRelativePath(Root, file).Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>The full path of a file called this. A name that leads out of the project is refused.</summary>
    public string FileOf(string name)
    {
        string file = Path.GetFullPath(Path.Combine(Root, name));
        string inside = Path.EndsInDirectorySeparator(Root) ? Root : Root + Path.DirectorySeparatorChar;
        return file.StartsWith(inside, StringComparison.Ordinal) ? file : throw new CommandRefused($"{name} isn't in the project, so it's left alone.");
    }
}
