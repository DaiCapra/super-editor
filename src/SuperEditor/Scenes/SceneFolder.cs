namespace SuperEditor.Scenes;

/// <summary>
/// The folder a project keeps its scenes in, <c>content/scenes</c>, with one scene in each file that ends in
/// <c>.scene</c>, which is JSON. A scene's name
/// is its file's path from there, with forward slashes and no extension, such as <c>rooms/hall</c>. A project's prefabs
/// are in <c>content/prefabs</c> beside it, in files that end in <c>.prefab</c>, and keep that after their names, as
/// <see cref="SceneNames"/> says.
/// </summary>
/// <param name="root">The folder.</param>
/// <param name="deep">
/// Whether the files in folders under it are scenes too, as they are in a project. They aren't beside a scene file
/// that's in no project, where the folders under it could hold anything.
/// </param>
public sealed class SceneFolder(string root, bool deep = true)
{
    internal const string Extension = ".scene";

    private const string ContentFolder = "content";
    private const string ScenesFolder = "scenes";
    private const string PrefabsFolder = "prefabs";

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
            return (new SceneFolder(ProjectScenesAbove(new DirectoryInfo(full))?.FullName ?? Path.Combine(full, ContentFolder, ScenesFolder)), null);
        }

        string beside = Path.GetDirectoryName(full) ?? full;
        var folder = ProjectScenesAbove(new DirectoryInfo(beside)) is { } scenes ? new SceneFolder(scenes.FullName) : new SceneFolder(beside, deep: false);
        return (folder, folder.NameOf(full));
    }

    /// <summary>The folder the prefabs are in. A folder that's no project's has them among its scenes.</summary>
    private string PrefabRoot => Project is null ? Root : Path.Combine(Path.GetDirectoryName(Root)!, PrefabsFolder);

    /// <summary>The name of every scene in the folder, in ordinal order, and after them those of the prefabs.</summary>
    public IReadOnlyList<string> Names() => [.. NamesIn(Root, Extension), .. NamesIn(PrefabRoot, SceneNames.PrefabExtension)];

    private IEnumerable<string> NamesIn(string folder, string extension) =>
        !Directory.Exists(folder) ? []
        : Directory.EnumerateFiles(folder, "*" + extension, deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Select(NameOf).Order(StringComparer.Ordinal);

    /// <summary>The file a scene of this name is kept in.</summary>
    public string FileOf(string name) => Path.Combine(RootOf(name), FileNameOf(name).Replace('/', Path.DirectorySeparatorChar));

    /// <summary>What a scene's file is called from the folder it's in, such as <c>crypt.scene</c>.</summary>
    internal static string FileNameOf(string name) => SceneNames.IsPrefab(name) ? name : name + Extension;

    private string RootOf(string name) => SceneNames.IsPrefab(name) ? PrefabRoot : Root;

    /// <summary>
    /// Whether a file is called what a scene of this name is, in the same case. Windows finds one in any case, and a game
    /// doesn't.
    /// </summary>
    public bool IsNamed(string name)
    {
        string folder = RootOf(name);
        foreach (string part in FileNameOf(name).Split(ScenePath.Separator))
        {
            // What a search would take for something else is no file's name.
            if (part.Length == 0 || part.All(letter => letter == '.') || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || !Directory.Exists(folder)
                || !Directory.EnumerateFileSystemEntries(folder, part).Any(found => Path.GetFileName(found) == part))
            {
                return false;
            }

            folder = Path.Combine(folder, part);
        }

        return true;
    }

    /// <summary>Whether a file of this name is a scene. The engine skips one whose name starts with a dot.</summary>
    internal static bool IsScene(string name) => name.EndsWith(Extension, StringComparison.Ordinal) && !name.StartsWith('.');

    /// <summary>The name of the scene a file under the folder holds.</summary>
    public string NameOf(string file)
    {
        if (SceneNames.IsPrefab(file))
        {
            return Path.GetRelativePath(PrefabRoot, file).Replace(Path.DirectorySeparatorChar, '/');
        }

        string relative = Path.GetRelativePath(Root, file).Replace(Path.DirectorySeparatorChar, '/');
        return relative.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? relative[..^Extension.Length] : relative;
    }

    /// <summary>The nearest <c>content/scenes</c> at or above a folder, or beside one it's in for prefabs, or null when there's none.</summary>
    private static DirectoryInfo? ProjectScenesAbove(DirectoryInfo? folder) => folder switch
    {
        null => null,
        _ when ProjectOf(folder) is not null => folder,
        { Name: PrefabsFolder, Parent: { Name: ContentFolder, Parent: not null } content } => new DirectoryInfo(Path.Combine(content.FullName, ScenesFolder)),
        _ => ProjectScenesAbove(folder.Parent),
    };

    private static DirectoryInfo? ProjectOf(DirectoryInfo scenes) =>
        scenes is { Name: ScenesFolder, Parent: { Name: ContentFolder, Parent: { } project } } ? project : null;
}
