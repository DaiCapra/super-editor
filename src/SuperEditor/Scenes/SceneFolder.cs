namespace SuperEditor.Scenes;

/// <summary>
/// The folder a project keeps its scenes in, <c>content/scenes</c>, with one scene in each JSON file. A scene's name
/// is its file's path from there, with forward slashes and no extension, such as <c>props/torch</c>.
/// </summary>
/// <param name="root">The folder.</param>
/// <param name="deep">
/// Whether the files in folders under it are scenes too, as they are in a project. They aren't beside a scene file
/// that's in no project, where the folders under it could hold anything.
/// </param>
public sealed class SceneFolder(string root, bool deep = true)
{
    internal const string Extension = ".json";

    private const string ContentFolder = "content";
    private const string ScenesFolder = "scenes";

    /// <summary>The folder's full path. It needn't be there: a project may have no scenes yet.</summary>
    public string Root { get; } = Path.GetFullPath(root);

    /// <summary>The folder of the project whose <c>content/scenes</c> this is, or null when it's no project's.</summary>
    public string? Project => ProjectOf(new DirectoryInfo(Root))?.FullName;

    /// <summary>
    /// The scenes folder for what the editor was started with, and the scene to open when that names one. A folder is
    /// a project's, whose scenes are in its <c>content/scenes</c>, unless it's that folder itself or one inside it. A
    /// file is a scene: one of a project's when it's somewhere under a <c>content/scenes</c>, and otherwise one among
    /// the files beside it.
    /// </summary>
    public static (SceneFolder Folder, string? Scene) Locate(string path)
    {
        string full = Path.GetFullPath(path);
        if (Directory.Exists(full))
        {
            return (new SceneFolder(ProjectScenesAbove(full) ?? Path.Combine(full, ContentFolder, ScenesFolder)), null);
        }

        string beside = Path.GetDirectoryName(full) ?? full;
        var folder = ProjectScenesAbove(beside) is { } scenes ? new SceneFolder(scenes) : new SceneFolder(beside, deep: false);
        return (folder, folder.NameOf(full));
    }

    /// <summary>The name of every scene in the folder, in ordinal order.</summary>
    public IReadOnlyList<string> Names()
    {
        if (!Directory.Exists(Root))
        {
            return [];
        }

        var search = deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        var names = Directory.EnumerateFiles(Root, "*" + Extension, search).Select(NameOf).ToList();
        names.Sort(StringComparer.Ordinal);
        return names;
    }

    /// <summary>The file a scene of this name is kept in.</summary>
    public string FileOf(string name) => Path.Combine(Root, name.Replace('/', Path.DirectorySeparatorChar) + Extension);

    /// <summary>The name of the scene a file under the folder holds.</summary>
    public string NameOf(string file)
    {
        string relative = Path.GetRelativePath(Root, file).Replace(Path.DirectorySeparatorChar, '/');
        return relative.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? relative[..^Extension.Length] : relative;
    }

    /// <summary>The nearest <c>content/scenes</c> at or above a folder, or null when it's in none.</summary>
    private static string? ProjectScenesAbove(string folder)
    {
        for (var at = new DirectoryInfo(folder); at is not null; at = at.Parent)
        {
            if (ProjectOf(at) is not null)
            {
                return at.FullName;
            }
        }

        return null;
    }

    private static DirectoryInfo? ProjectOf(DirectoryInfo scenes) =>
        scenes is { Name: ScenesFolder, Parent: { Name: ContentFolder, Parent: { } project } } ? project : null;
}
