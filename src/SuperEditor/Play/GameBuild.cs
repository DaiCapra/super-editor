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

    public static ProgramCommand Command(GameProfile profile) => new(
        "dotnet",
        // Super builds every shader for the browser as well where it can, which a game on the desktop never reads.
        ["build", profile.Project, "-c", Configuration, "-p:SuperWebShaders=false", "-nologo", "-v:q"],
        profile.Root,
        // Keeps MSBuild running between builds, so the next one starts warm.
        new Dictionary<string, string?> { ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "1" });

    /// <summary>Whether the last build was of sources with this stamp and the game it made is still there.</summary>
    public static bool IsCurrent(GameProfile profile, string stamp) =>
        stamp.Length > 0 && stamp == LastStamp(profile) && File.Exists(profile.Exe(Configuration));

    /// <summary>Keeps the stamp of what was just built. An empty one, for sources that couldn't be listed, isn't kept.</summary>
    public static void KeepStamp(GameProfile profile, string stamp)
    {
        // Without it the next Play builds again, which is slower and no worse.
        string file = StampFile(profile);
        if (stamp.Length > 0)
        {
            TextFiles.Try(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, stamp);
            });
        }
    }

    /// <summary>The stamp the last build left, or nothing when there's none to read.</summary>
    private static string LastStamp(GameProfile profile)
    {
        string stamp = "";
        TextFiles.Try(() => stamp = File.ReadAllText(StampFile(profile)));
        return stamp;
    }

    /// <summary>
    /// Where the stamp of the last build's sources is kept: in the game's <c>obj</c> folder, which a project's
    /// <c>.gitignore</c> leaves out and a clean takes with it.
    /// </summary>
    private static string StampFile(GameProfile profile) =>
        Path.Combine(profile.GameFolder, "obj", $"super-editor.{Configuration}.sources");
}
