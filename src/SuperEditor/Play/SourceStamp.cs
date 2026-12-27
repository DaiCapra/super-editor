using System.Security.Cryptography;
using System.Text;
using SuperEditor.Commands;

namespace SuperEditor.Play;

/// <summary>
/// Tells whether what a game is built from has changed: file by file for <see cref="SourceSnapshot"/>, or as a short
/// text that's another one after any change. It goes by each file's path, time and size, which a directory listing
/// already holds, so no file is opened.
/// </summary>
public static class SourceStamp
{
    /// <summary>What a build of the engine reads in its checkout. The rest, such as its docs, needs no build.</summary>
    private static readonly string[] EngineInputs = ["src", "tools", "third_party", "Directory.Build.props", "global.json"];

    /// <summary>
    /// The folders that hold nothing a build reads, wherever they are: what a build writes, the editor's own, whose
    /// history grows with every command, and the schemas, which the game writes itself and no cook reads.
    /// </summary>
    private static readonly string[] LeftOut = ["bin", "obj", StateFolder.Name, ".schemas"];

    /// <summary>The files that say what the records of a game are. The rest of a build is content.</summary>
    private static readonly string[] CodeFiles = [".cs", ".csproj", ".props", ".targets"];

    /// <summary>Every file the profile says the game is built from, by its path from the root, with what tells one version of it from another.</summary>
    public static IReadOnlyDictionary<string, string> Files(GameProfile profile)
    {
        var (folders, files) = Own(profile);
        foreach (string input in EngineFiles(profile))
        {
            (Directory.Exists(input) ? folders : files).Add(input);
        }

        return Look(profile.Root, folders, profile.SourceExcludes, files, null);
    }

    /// <summary>The folders whose files a game is built from, the engine's among them, for whoever watches them for changes.</summary>
    public static IReadOnlyList<string> Folders(GameProfile profile) =>
        [.. Own(profile).Folders.Concat(EngineFiles(profile)).Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Whether a file is in a folder that no build reads, so that a change of it means nothing.</summary>
    public static bool IsLeftOut(string file) =>
        file.Split('/', '\\').Any(part => LeftOut.Contains(part, StringComparer.OrdinalIgnoreCase));

    /// <summary>The stamp of only the game's own code, which stays the same when its content or the engine changes.</summary>
    public static string OfCode(GameProfile profile)
    {
        var (folders, files) = Own(profile);
        return Of(profile.Root, folders, profile.SourceExcludes, files, file => CodeFiles.Contains(file.Extension, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The stamp of every file under some folders, and of some single files, with paths counted from
    /// <paramref name="root"/>. The excluded folders and those in <see cref="LeftOut"/> are left out, and a folder or
    /// file that isn't there adds nothing.
    /// </summary>
    /// <param name="counts">Which of the files in the folders count. Without it they all do.</param>
    public static string Of(string root, IEnumerable<string> folders, IEnumerable<string> excluded, IEnumerable<string> files, Func<FileInfo, bool>? counts = null)
    {
        var lines = Look(root, folders, excluded, files, counts).Select(file => $"{file.Key}|{file.Value}").Order(StringComparer.Ordinal);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));
    }

    /// <summary>What tells a file as it is now from what it was before or will be: its time and its size.</summary>
    internal static string Version(FileInfo file) => $"{file.LastWriteTimeUtc.Ticks}|{file.Length}";

    private static Dictionary<string, string> Look(string root, IEnumerable<string> folders, IEnumerable<string> excluded, IEnumerable<string> files, Func<FileInfo, bool>? counts)
    {
        var skipped = excluded.Select(Whole).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in folders
            .Select(Whole)
            .Where(seen.Add)
            .SelectMany(folder => Files(new DirectoryInfo(folder), skipped))
            .Where(file => counts is null || counts(file))
            .Concat(files.Select(file => new FileInfo(file)).Where(file => file.Exists)))
        {
            found[Path.GetRelativePath(root, file.FullName)] = Version(file);
        }

        return found;
    }

    /// <summary>The folders and the single files of the game itself, without the engine's.</summary>
    private static (List<string> Folders, List<string> Files) Own(GameProfile profile)
    {
        string[] projects = [profile.Project, .. profile.Libraries];
        return ([.. projects.Select(project => Path.GetDirectoryName(project)!), .. profile.SourceFolders],
            [Path.Combine(profile.Root, GameProfile.FileName), Path.Combine(profile.Root, "Directory.Build.props")]);
    }

    private static IEnumerable<string> EngineFiles(GameProfile profile) =>
        profile.EngineFolder is { } engine ? EngineInputs.Select(input => Path.Combine(engine, input)) : [];

    private static string Whole(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    private static IEnumerable<FileInfo> Files(DirectoryInfo folder, HashSet<string> skipped)
    {
        if (!folder.Exists || skipped.Contains(folder.FullName))
        {
            return [];
        }

        return folder.EnumerateFiles().Concat(folder.EnumerateDirectories()
            .Where(child => !LeftOut.Contains(child.Name, StringComparer.OrdinalIgnoreCase))
            .SelectMany(child => Files(child, skipped)));
    }
}
