using SuperEditor.Files;

namespace SuperEditor.Play;

/// <summary>
/// How a project's game is built, and whether it has to be: a build that succeeds leaves the <see cref="SourceStamp"/>
/// of what it was made from behind, and a game whose sources still have that stamp is played as it is.
/// </summary>
public static class GameBuild
{
    /// <summary>The build that's played. A debug one builds fastest and says the most when it goes wrong.</summary>
    public const string Configuration = "Debug";

    /// <summary>
    /// The stamp of the game's sources now, or an empty one when they can't be listed. Every file is, which takes a moment
    /// in a big project, so it's done off the window's thread.
    /// </summary>
    public static Task<string> Look(GameProfile profile) =>
        Task.Run(() => SourceStamp.Of(profile)).ContinueWith(look => look.IsCompletedSuccessfully ? look.Result : "");

    /// <summary>The stamp of only the game's code now, or an empty one when it can't be listed, looked at as <see cref="Look"/> does.</summary>
    public static Task<string> LookAtCode(GameProfile profile) =>
        Task.Run(() => SourceStamp.OfCode(profile)).ContinueWith(look => look.IsCompletedSuccessfully ? look.Result : "");

    public static ProgramCommand Command(GameProfile profile) => new(
        "dotnet",
        // Super builds every shader for the browser as well where it can, which a game on the desktop never reads.
        ["build", profile.Project, "-c", Configuration, "-p:SuperWebShaders=false", "-nologo", "-v:q"],
        profile.Root,
        // Keeps MSBuild running between builds, so the next one starts warm.
        new Dictionary<string, string?> { ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "1" });

    /// <summary>Whether the last build was of sources with this stamp and the game it made is still there.</summary>
    public static bool IsCurrent(GameProfile profile, string stamp) =>
        stamp.Length > 0 && stamp == LastStamp(StampFile(profile)) && File.Exists(profile.Exe(Configuration));

    /// <summary>Whether the game wrote its schemas when its code had this stamp.</summary>
    public static bool SchemasAreCurrent(GameProfile profile, string code) => code.Length > 0 && code == LastStamp(SchemasFile(profile));

    /// <summary>Keeps the stamp of what was just built.</summary>
    public static void KeepStamp(GameProfile profile, string stamp) => Keep(StampFile(profile), stamp);

    /// <summary>Keeps the stamp of the code whose schemas the game has just written.</summary>
    public static void KeepSchemas(GameProfile profile, string code) => Keep(SchemasFile(profile), code);

    /// <summary>Keeps a stamp. An empty one, for sources that couldn't be listed, isn't kept.</summary>
    private static void Keep(string file, string stamp)
    {
        // Without it the same is done once more, which is slower and no worse.
        if (stamp.Length > 0)
        {
            TextFiles.Try(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, stamp);
            });
        }
    }

    /// <summary>The stamp a file has, or nothing when there's none to read.</summary>
    private static string LastStamp(string file)
    {
        string stamp = "";
        TextFiles.Try(() => stamp = File.ReadAllText(file));
        return stamp;
    }

    /// <summary>
    /// Where the stamp of the last build's sources is kept: in the game's <c>obj</c> folder, which a project's
    /// <c>.gitignore</c> leaves out and a clean takes with it.
    /// </summary>
    private static string StampFile(GameProfile profile) =>
        Path.Combine(profile.GameFolder, "obj", $"super-editor.{Configuration}.sources");

    /// <summary>Where the stamp of the code is kept that the schemas were last written from, beside the build's.</summary>
    private static string SchemasFile(GameProfile profile) => Path.Combine(profile.GameFolder, "obj", "super-editor.schemas");
}
