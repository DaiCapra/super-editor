using System.Security;
using Super;
using SuperEditor.Files;

namespace SuperEditor.Play;

/// <summary>How much of a game a build does.</summary>
public enum BuildSize
{
    /// <summary>Nothing: the last build is as good as another.</summary>
    None,

    /// <summary>Only its content is cooked, as only that has changed.</summary>
    Content,

    /// <summary>Only the projects that changed are built, and those that use them, with nothing restored and the engine left as it is.</summary>
    Changed,

    /// <summary>Everything is, by an ordinary build.</summary>
    Everything,
}

/// <summary>
/// The least that has to be built for a game to be as its sources are now. An ordinary build looks through every project
/// the game uses, the engine's too, even when one scene has changed, and that's most of the wait for Play.
/// </summary>
/// <param name="Size">How much is built.</param>
/// <param name="Steps">What's run for it, one after the other.</param>
/// <param name="Why">What a build of everything is for, or null for a smaller one.</param>
public sealed record BuildPlan(BuildSize Size, IReadOnlyList<ProgramCommand> Steps, string? Why = null)
{
    /// <summary>The files that say how a game is built. After a change of one, only a build of everything is sure to be right.</summary>
    private static readonly string[] ProjectFiles = [".csproj", ".props", ".targets", ".user"];

    /// <summary>Super builds every shader for the browser as well where it can, which a game on the desktop never reads.</summary>
    private const string NoWebShaders = "-p:SuperWebShaders=false";

    /// <summary>A game that plays keeps the cook running for what's saved meanwhile. From a copy, that doesn't keep the engine from being built.</summary>
    private const string CookFromCopy = "-p:SuperCookFromCopy=true";

    /// <summary>What has to be built, by what changed since the last build.</summary>
    /// <param name="now">The sources as they are.</param>
    /// <param name="built">The sources as the last build had them, or null when there was none.</param>
    public static BuildPlan For(GameProfile profile, SourceSnapshot now, SourceSnapshot? built)
    {
        if (built is null || !File.Exists(profile.Exe(GameBuild.Configuration)))
        {
            return Everything(profile, "there's no build yet");
        }

        var changed = now.Since(built).Select(name => Path.GetFullPath(Path.Combine(profile.Root, name))).ToList();
        if (changed.Count == 0)
        {
            return new BuildPlan(BuildSize.None, []);
        }

        if (changed.Find(file => IsOfEngine(profile, file)) is { } engine)
        {
            return Everything(profile, $"the engine's {Path.GetFileName(engine)} changed");
        }

        if (changed.Find(IsOfProject) is { } project)
        {
            return Everything(profile, $"{profile.FromRoot(project)} changed");
        }

        var cook = CookOf(profile);
        var content = changed.Where(file => cook?.Roots.Any(root => Within(root, file)) == true).ToList();

        // A root that's cooked only in part can hold files that a build does something else with.
        if (cook is not null && content.Any(file => cook.Only?.Keys.Any(root => Within(root, file)) == true))
        {
            return Everything(profile, "content changed that isn't only cooked");
        }

        var code = changed.Except(content).Concat(content.Where(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))).ToList();
        if (code.Count == 0)
        {
            return new BuildPlan(BuildSize.Content, [Cook(profile, cook!)]);
        }

        if (!profile.FastBuild)
        {
            return Everything(profile, "its launcher.json has fast builds off");
        }

        // A build of the game cooks its content too, unless it's told not to and the cook is run by itself.
        bool cooksItself = cook is null || profile.SkipCookProperty is null;
        var build = Fast(profile, code, cooksItself);
        return new BuildPlan(BuildSize.Changed, cooksItself || content.Count == 0 ? [build] : [build, Cook(profile, cook!)]);
    }

    /// <summary>An ordinary build of the game and all it's built from.</summary>
    public static BuildPlan Everything(GameProfile profile, string why) => new(
        BuildSize.Everything,
        [Dotnet(profile, "build", profile.Project, "-c", GameBuild.Configuration, "--artifacts-path", profile.BuildFolder, NoWebShaders, CookFromCopy, "-nologo", "-v:q")],
        why);

    /// <summary>
    /// Builds the libraries from the first that changed on, as a later one can use it, and the game. One run of MSBuild
    /// does them all, as each run takes a moment to start and to read what the projects share.
    /// </summary>
    private static ProgramCommand Fast(GameProfile profile, List<string> changed, bool cooks)
    {
        var folders = profile.Libraries.Select(library => Path.GetDirectoryName(library)!).ToList();
        int first = changed.Select(file => LibraryOf(folders, profile.GameFolder, file)).Where(index => index >= 0).DefaultIfEmpty(folders.Count).Min();
        var projects = profile.Libraries.Skip(first).Select(library => Line(library, null)).Append(Line(profile.Project, cooks ? null : profile.SkipCookProperty));
        string file = Path.Combine(profile.BuildFolder, "changed.proj");
        string text = string.Join('\n', ["<Project>", "  <Target Name=\"Build\">", .. projects, "  </Target>", "</Project>", ""]);
        return Dotnet(profile, "msbuild", file, $"-p:Configuration={GameBuild.Configuration}", "-p:BuildProjectReferences=false",
            $"-p:ArtifactsPath={profile.BuildFolder}", NoWebShaders, CookFromCopy, "-m:1", "-nologo", "-v:q") with { Writes = (file, text) };

        static string Line(string project, string? skipCook) =>
            $"    <MSBuild Projects=\"{SecurityElement.Escape(project)}\" Targets=\"Build\"{(skipCook is null ? "" : $" Properties=\"{SecurityElement.Escape(skipCook)}=true\"")} />";
    }

    /// <summary>The place of the library a file is in, by the innermost folder that has it, or -1 for a file of the game's own or its content.</summary>
    private static int LibraryOf(List<string> folders, string game, string file)
    {
        string? inner = folders.Append(game).Where(folder => Within(folder, file)).MaxBy(folder => folder.Length);
        return inner is null || inner == game ? -1 : folders.IndexOf(inner);
    }

    private static ProgramCommand Cook(GameProfile profile, DevSettings cook) => Dotnet(profile,
    [
        cook.Tool,
        .. cook.Roots.SelectMany(root => new[] { "--content", root }.Concat((cook.Only?.GetValueOrDefault(root) ?? []).SelectMany(only => new[] { "--only", only }))),
        "--out", profile.ContentFolder(GameBuild.Configuration), "--target", cook.Target,
    ]);

    /// <summary>What the last build said about the game's content and how it's cooked, or null when there's none or it can't be done without a build.</summary>
    private static DevSettings? CookOf(GameProfile profile)
    {
        DevSettings? cook = null;
        try
        {
            TextFiles.Try(() => cook = DevSettings.Read(Path.Combine(Path.GetDirectoryName(profile.Exe(GameBuild.Configuration))!, DevSettings.FileName)));
        }
        catch (ContentException)
        {
            // The build writes it again.
        }

        return cook is not null && File.Exists(cook.Tool) && Directory.Exists(profile.ContentFolder(GameBuild.Configuration)) ? cook : null;
    }

    private static ProgramCommand Dotnet(GameProfile profile, params string[] arguments) => new(
        "dotnet",
        arguments,
        profile.Root,
        // Keeps MSBuild running between builds, so the next one starts warm.
        new Dictionary<string, string?> { ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "1" });

    private static bool IsOfEngine(GameProfile profile, string file) => profile.EngineFolder is { } engine && Within(engine, file);

    private static bool IsOfProject(string file) =>
        ProjectFiles.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase) || Path.GetFileName(file) == GameProfile.FileName;

    private static bool Within(string folder, string file) =>
        file.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
