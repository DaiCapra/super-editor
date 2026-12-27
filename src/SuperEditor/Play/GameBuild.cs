using SuperEditor.Files;

namespace SuperEditor.Play;

/// <summary>What the editor keeps about a game's builds: which sources the last one was made of, and which code the schemas were last written from.</summary>
public static class GameBuild
{
    /// <summary>The build that's played. A debug one builds fastest and says the most when it goes wrong.</summary>
    public const string Configuration = "Debug";

    /// <summary>
    /// Looks through the game's sources for what has to be built. Every file is listed, which takes a moment in a big
    /// project, so it's done off the window's thread. Sources that can't be listed are all built, and nothing is kept of that.
    /// </summary>
    public static Task<(BuildPlan Plan, SourceSnapshot? Sources)> Look(GameProfile profile) => Task.Run<(BuildPlan, SourceSnapshot?)>(() =>
    {
        try
        {
            var now = SourceSnapshot.Of(profile);
            return (BuildPlan.For(profile, now, SourceSnapshot.Read(SourcesFile(profile))), now);
        }
        catch (Exception exception) when (TextFiles.IsFailure(exception))
        {
            return (BuildPlan.Everything(profile, "its sources couldn't be looked through"), null);
        }
    });

    /// <summary>The stamp of only the game's code now, or an empty one when it can't be listed, looked at as <see cref="Look"/> does.</summary>
    public static Task<string> LookAtCode(GameProfile profile) =>
        Task.Run(() => SourceStamp.OfCode(profile)).ContinueWith(look => look.IsCompletedSuccessfully ? look.Result : "");

    /// <summary>Whether the editor has built the game before.</summary>
    public static bool WasBuilt(GameProfile profile) => File.Exists(SourcesFile(profile));

    /// <summary>Whether the game wrote its schemas when its code had this stamp.</summary>
    public static bool SchemasAreCurrent(GameProfile profile, string code)
    {
        string stamp = "";
        TextFiles.Try(() => stamp = File.ReadAllText(SchemasFile(profile)));
        return code.Length > 0 && code == stamp;
    }

    /// <summary>Keeps what was just built.</summary>
    public static void KeepSources(GameProfile profile, SourceSnapshot sources) => sources.Write(SourcesFile(profile));

    /// <summary>Keeps the stamp of the code whose schemas the game has just written. An empty one, for code that couldn't be listed, isn't kept.</summary>
    public static void KeepSchemas(GameProfile profile, string code)
    {
        // Without it the same is done once more, which is slower and no worse.
        if (code.Length > 0)
        {
            TextFiles.Try(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SchemasFile(profile))!);
                File.WriteAllText(SchemasFile(profile), code);
            });
        }
    }

    /// <summary>Where the last build's sources are listed: beside what it made, so that who deletes one deletes both.</summary>
    private static string SourcesFile(GameProfile profile) => Path.Combine(profile.BuildFolder, $"{Configuration}.sources");

    /// <summary>
    /// Where the stamp of the code is kept that the schemas were last written from: in the game's <c>obj</c> folder, which
    /// a project's <c>.gitignore</c> leaves out and a clean takes with it.
    /// </summary>
    private static string SchemasFile(GameProfile profile) => Path.Combine(profile.GameFolder, "obj", "super-editor.schemas");
}
