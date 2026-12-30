using SuperEditor.Commands;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Browser;

/// <summary>
/// Lists a project's <c>content</c> folder as it is on disk. A folder is named by its path from there, such as
/// <c>models/props</c>, and the content folder itself by an empty text. What starts with a dot is left out, as the
/// engine leaves it out too.
/// </summary>
/// <param name="records">What knows which folders are catalogs.</param>
public sealed class ContentFolder(ProjectFolder project, RecordFolder records)
{
    /// <summary>What the engine cooks each kind of file from. A model's are in <see cref="RecordFolder"/>, which lists them for a form too.</summary>
    private static readonly (FileKind Kind, string[] Extensions)[] Known =
    [
        (FileKind.Model, RecordFolder.ModelExtensions),
        (FileKind.Texture, [".png", ".jpg", ".jpeg", ".tga", ".hdr"]),
        (FileKind.Sound, [".wav", ".ogg", ".mp3"]),
        (FileKind.Font, [".ttf", ".otf"]),
    ];

    private readonly string _root = project.FileOf(RecordFolder.ContentFolder);

    /// <summary>The folder a file or a folder is in. The content folder is in itself.</summary>
    public static string Above(string path) => path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : "";

    /// <summary>A folder and all those it's in, from the top down. The content folder itself is left out.</summary>
    internal static IEnumerable<string> DownTo(string folder) => folder.Length == 0 ? [] : DownTo(Above(folder)).Append(folder);

    /// <summary>What a file or a folder is called from the project's folder, such as <c>content/models/axe.glb</c>.</summary>
    public static string InProject(string path) => path.Length == 0 ? RecordFolder.ContentFolder : $"{RecordFolder.ContentFolder}/{path}";

    /// <summary>Every folder, with the content folder first, or none when the project has no content yet.</summary>
    public IReadOnlyList<string> Folders() =>
        Directory.Exists(_root) ? [.. RecordFolder.FoldersFrom(_root).Select(NameOf)] : [];

    /// <summary>What's in one folder: the folders in it and its files.</summary>
    public IEnumerable<ContentItem> In(string folder)
    {
        var catalogs = records.Catalogs();
        string full = FileOf(folder);
        return Directory.EnumerateDirectories(full)
            .Where(IsShown)
            .Select(inside => new ContentItem(NameOf(inside), FileKind.Folder))
            .Concat(FilesOf(full, catalogs));
    }

    /// <summary>The files in a folder and in all the folders under it.</summary>
    public IEnumerable<ContentItem> Under(string folder)
    {
        var catalogs = records.Catalogs();
        return RecordFolder.FoldersFrom(FileOf(folder)).SelectMany(inside => FilesOf(inside, catalogs));
    }

    /// <summary>A folder gives its files with their sizes and times, which is much quicker than asking for each.</summary>
    private IEnumerable<ContentItem> FilesOf(string folder, IReadOnlyList<string> catalogs) => new DirectoryInfo(folder)
        .EnumerateFiles()
        .Where(file => IsShown(file.Name))
        .Select(file =>
        {
            string path = NameOf(file.FullName);
            return new ContentItem(path, KindOf(path, catalogs), file.Length, file.LastWriteTimeUtc);
        });

    private static FileKind KindOf(string path, IReadOnlyList<string> catalogs)
    {
        if (ContentFiles.SceneIn(path) is { } scene)
        {
            return SceneNames.IsPrefab(scene) ? FileKind.Prefab : FileKind.Scene;
        }

        if (RecordFolder.IsRecord(ContentFiles.NameOf(path)))
        {
            return catalogs.Any(catalog => IsIn(path, catalog)) ? FileKind.Record : FileKind.Other;
        }

        return KindOf(path);
    }

    /// <summary>The kind of a file that's no JSON, by its extension.</summary>
    internal static FileKind KindOf(string path)
    {
        string extension = Path.GetExtension(path);
        return Known.Where(known => known.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase)).Select(known => known.Kind).FirstOrDefault(FileKind.Other);
    }

    /// <summary>Whether a path is somewhere under a folder.</summary>
    public static bool IsIn(string path, string folder) => folder.Length == 0 || path.StartsWith(folder + "/", StringComparison.Ordinal);

    private static bool IsShown(string path) => !Path.GetFileName(path).StartsWith('.');

    private string FileOf(string path) => project.FileOf(InProject(path));

    private string NameOf(string file) => file.Length == _root.Length ? "" : file[(_root.Length + 1)..].Replace(Path.DirectorySeparatorChar, '/');
}
