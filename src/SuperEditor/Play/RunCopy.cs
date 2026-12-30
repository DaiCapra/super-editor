using SuperEditor.Files;

namespace SuperEditor.Play;

/// <summary>
/// The copy of a build that the game runs from. A running program keeps its files from being written, so a game that ran
/// where it's built would have to end before the next build could begin.
/// </summary>
public static class RunCopy
{
    /// <summary>The file in the copy that lists what was copied into it, so that what the game wrote there itself is known from that.</summary>
    private const string ListName = "super-editor.copied";

    /// <summary>
    /// The folder of the cooked content. A running game cooks what's saved into its copy, so there the copy's own files are
    /// looked at too. Elsewhere a file the game has changed, such as its settings, stays until the build has another.
    /// </summary>
    private const string Content = "content";

    /// <summary>Makes the copy a game is played from hold its last build.</summary>
    /// <exception cref="IOException">A file can't be written, such as while a game still runs from there.</exception>
    public static void Update(GameProfile profile) =>
        Update(Path.GetDirectoryName(profile.Exe(GameBuild.Configuration))!, Path.GetDirectoryName(profile.PlayedExe)!);

    /// <summary>
    /// Makes the copy hold what the build does, and copies only what's other than it was. What the game wrote there itself,
    /// such as its saves, stays.
    /// </summary>
    /// <exception cref="IOException">A file can't be written, such as while a game still runs from there.</exception>
    public static void Update(string build, string copy)
    {
        Directory.CreateDirectory(copy);
        string list = Path.Combine(copy, ListName);
        var before = SourceSnapshot.Read(list)?.Files ?? new Dictionary<string, string>();
        var now = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in new DirectoryInfo(build).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            string name = Path.GetRelativePath(build, file.FullName);
            string version = now[name] = SourceStamp.Version(file);
            var to = new FileInfo(Path.Combine(copy, name));
            bool same = to.Exists && before.GetValueOrDefault(name) == version
                && (!name.StartsWith(Content + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || SourceStamp.Version(to) == version);
            if (!same)
            {
                Directory.CreateDirectory(to.DirectoryName!);

                // The cook gives one file several names: in its cache, in the build and in the copy. Windows can't copy such a file
                // over itself, and writing in it would change it under the other names too, so only this name goes first.
                to.Delete();
                file.CopyTo(to.FullName);
            }
        }

        foreach (string gone in before.Keys.Where(name => !now.ContainsKey(name)))
        {
            // Its folder can be gone too.
            TextFiles.Try(() => File.Delete(Path.Combine(copy, gone)));
        }

        new SourceSnapshot(now).Write(list);
    }
}
