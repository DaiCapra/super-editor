using System.Security.Cryptography;
using System.Text;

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

    /// <summary>The stamp of everything the profile says the game is built from.</summary>
    public static string Of(GameProfile profile)
    {
        string[] projects = [profile.Project, .. profile.Libraries];
        var folders = projects.Select(project => Path.GetDirectoryName(project)!).Concat(profile.SourceFolders).ToList();
        var files = new List<string> { Path.Combine(profile.Root, GameProfile.FileName), Path.Combine(profile.Root, "Directory.Build.props") };
        foreach (string input in profile.EngineFolder is { } engine ? EngineInputs.Select(input => Path.Combine(engine, input)) : [])
        {
            (Directory.Exists(input) ? folders : files).Add(input);
        }

        return Of(profile.Root, folders, profile.SourceExcludes, files);
    }

    /// <summary>
    /// The stamp of every file under some folders, and of some single files, with paths counted from
    /// <paramref name="root"/>. Build output (<c>bin</c> and <c>obj</c>) and the excluded folders are left out, and a
    /// folder or file that isn't there adds nothing.
    /// </summary>
    public static string Of(string root, IEnumerable<string> folders, IEnumerable<string> excluded, IEnumerable<string> files)
    {
        var skipped = excluded.Select(Whole).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lines = folders
            .Select(Whole)
            .Where(seen.Add)
            .SelectMany(folder => Files(new DirectoryInfo(folder), skipped))
            .Concat(files.Select(file => new FileInfo(file)).Where(file => file.Exists))
            .Select(file => $"{Path.GetRelativePath(root, file.FullName)}|{file.LastWriteTimeUtc.Ticks}|{file.Length}")
            .Distinct()
            .Order(StringComparer.Ordinal);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));
    }

    public static string Read(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllText(file) : "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    public static void Write(string file, string stamp)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, stamp);
    }

    private static string Whole(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    private static IEnumerable<FileInfo> Files(DirectoryInfo folder, HashSet<string> skipped)
    {
        if (!folder.Exists || skipped.Contains(folder.FullName))
        {
            return [];
        }

        return folder.EnumerateFiles().Concat(folder.EnumerateDirectories()
            .Where(child => !IsBuildOutput(child.Name))
            .SelectMany(child => Files(child, skipped)));
    }

    private static bool IsBuildOutput(string name) =>
        name.Equals("bin", StringComparison.OrdinalIgnoreCase) || name.Equals("obj", StringComparison.OrdinalIgnoreCase);
}
