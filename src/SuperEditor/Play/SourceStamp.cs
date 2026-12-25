using System.Security.Cryptography;
using System.Text;
using SuperEditor.Commands;

namespace SuperEditor.Play;

/// <summary>
/// A short text that changes when anything a game is built from changes, so a game whose sources are as its last
/// build left them is played without building it again. It's made from each file's path, time and size, which a
/// directory listing already holds, so no file is opened.
/// </summary>
public static class SourceStamp
{
    /// <summary>What a build of the engine reads in its checkout. The rest, such as its docs, needs no build.</summary>
    private static readonly string[] EngineInputs = ["src", "tools", "third_party", "Directory.Build.props", "global.json"];

    /// <summary>
    /// The folders that hold nothing a build reads, wherever they are: what a build writes, and the editor's own, whose
    /// history grows with every command.
    /// </summary>
    private static readonly string[] LeftOut = ["bin", "obj", StateFolder.Name];

    /// <summary>The files that say what the records of a game are. The rest of a build is content.</summary>
    private static readonly string[] CodeFiles = [".cs", ".csproj", ".props", ".targets"];

    /// <summary>The stamp of everything the profile says the game is built from.</summary>
    public static string Of(GameProfile profile)
    {
        var (folders, files) = Own(profile);
        foreach (string input in profile.EngineFolder is { } engine ? EngineInputs.Select(input => Path.Combine(engine, input)) : [])
        {
            (Directory.Exists(input) ? folders : files).Add(input);
        }

        return Of(profile.Root, folders, profile.SourceExcludes, files);
    }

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
        var skipped = excluded.Select(Whole).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lines = folders
            .Select(Whole)
            .Where(seen.Add)
            .SelectMany(folder => Files(new DirectoryInfo(folder), skipped))
            .Where(file => counts is null || counts(file))
            .Concat(files.Select(file => new FileInfo(file)).Where(file => file.Exists))
            .Select(file => $"{Path.GetRelativePath(root, file.FullName)}|{file.LastWriteTimeUtc.Ticks}|{file.Length}")
            .Distinct()
            .Order(StringComparer.Ordinal);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));
    }

    /// <summary>The folders and the single files of the game itself, without the engine's.</summary>
    private static (List<string> Folders, List<string> Files) Own(GameProfile profile)
    {
        string[] projects = [profile.Project, .. profile.Libraries];
        return ([.. projects.Select(project => Path.GetDirectoryName(project)!), .. profile.SourceFolders],
            [Path.Combine(profile.Root, GameProfile.FileName), Path.Combine(profile.Root, "Directory.Build.props")]);
    }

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
