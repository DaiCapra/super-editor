using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Play;

/// <summary>
/// What a project says about its game in <c>launcher.json</c>, at the project's root: the file the launcher reads
/// too, so a game that plays from there plays from here. Only what the editor uses is read. Every path is a full one.
/// </summary>
/// <param name="Root">The project's folder, which holds the file.</param>
/// <param name="Name">What the game is called.</param>
/// <param name="Project">The project file that builds the game.</param>
/// <param name="ExeName">The program's name without an extension.</param>
/// <param name="Libraries">The project files of what the game is built from besides itself.</param>
/// <param name="SourceFolders">Folders besides the projects' own whose files go into a build, such as the game's data.</param>
/// <param name="SourceExcludes">Folders inside those that no build reads.</param>
/// <param name="EngineFolder">The Super checkout the game builds against, or null when it uses a package.</param>
/// <param name="StartArguments">What the game is started with to go straight into play, past any menu it has.</param>
/// <param name="SceneArguments">
/// What the game is started with to open one scene, with <see cref="ScenePlace"/> where the scene's name goes, or null for
/// a game that doesn't say how. The launcher has no use for it.
/// </param>
/// <param name="RecordFolder">Where the game saves the videos it records of itself, or null for a game that records none.</param>
/// <param name="FastBuild">Whether the projects that changed may be built without the ones they use.</param>
/// <param name="SkipCookProperty">The property that has a build of the game leave its content alone, or null when it has none.</param>
/// <param name="SavesVariable">The environment variable that tells the game where its saves are, as the launcher does.</param>
/// <param name="FieldEditorProject">The project file that builds the field editors the project has of its own, or null when it has none. The launcher has no use for it.</param>
public sealed record GameProfile(
    string Root,
    string Name,
    string Project,
    string ExeName,
    string TargetFramework,
    IReadOnlyList<string> Libraries,
    IReadOnlyList<string> SourceFolders,
    IReadOnlyList<string> SourceExcludes,
    string? EngineFolder,
    IReadOnlyList<string> StartArguments,
    IReadOnlyList<string>? SceneArguments,
    string? RecordFolder,
    bool FastBuild,
    string? SkipCookProperty,
    string SavesVariable,
    string? FieldEditorProject)
{
    public const string FileName = "launcher.json";

    /// <summary>What stands for the scene's name in the arguments that open one.</summary>
    public const string ScenePlace = "{scene}";

    /// <summary>What a project writes in the file so that its game can be started in one scene.</summary>
    public const string SceneExample = "\"starts\": { \"scene\": [\"--scene\", \"" + ScenePlace + "\"] }";

    /// <summary>The folder the game's project is in.</summary>
    public string GameFolder => Path.GetDirectoryName(Project)!;

    /// <summary>
    /// The folder the editor builds the game in, with all it's built from. Nothing else builds there, so a build of the
    /// editor's and one from a terminal, an IDE or the launcher don't get in each other's way.
    /// </summary>
    public string BuildFolder => Path.Combine(GameFolder, "bin", "editor");

    /// <summary>The program a build makes.</summary>
    public string Exe(string configuration) =>
        Path.Combine(BuildFolder, "bin", Path.GetFileNameWithoutExtension(Project), configuration.ToLowerInvariant(), ExeFile);

    /// <summary>The program that's played: a copy of the one a build makes, so that the next build needn't wait for the game to end.</summary>
    public string PlayedExe => Path.Combine(BuildFolder, "run", ExeFile);

    /// <summary>Where the game's saves are, which is where the launcher has them too.</summary>
    public string SavesFolder(string configuration) => Path.Combine(GameFolder, "bin", configuration, TargetFramework, "saves");

    private string ExeFile => ExeName + (OperatingSystem.IsWindows() ? ".exe" : "");

    /// <summary>The folder with the content that a build cooks.</summary>
    public string ContentFolder(string configuration) => Path.Combine(Path.GetDirectoryName(Exe(configuration))!, "content");

    /// <summary>The assembly that a build makes of the project's own field editors, or null when it has none.</summary>
    public string? FieldEditorAssembly(string configuration) => FieldEditorProject is { } project
        ? Path.Combine(Path.GetDirectoryName(project)!, "bin", configuration, TargetFramework, Path.GetFileNameWithoutExtension(project) + ".dll")
        : null;

    /// <summary>What the game is started with: to open a scene, such as <c>props/torch</c>, or as usual without one.</summary>
    public IReadOnlyList<string> Arguments(string? scene) => scene is not null && SceneArguments is { } arguments
        ? [.. arguments.Select(argument => argument.Replace(ScenePlace, scene))]
        : StartArguments;

    /// <summary>A path as the project would write it: from its root, with forward slashes.</summary>
    public string FromRoot(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

    /// <summary>The first folder from <paramref name="start"/> upwards that holds the file, or null when none does.</summary>
    public static string? FindRoot(string? start) =>
        start is null || File.Exists(Path.Combine(start, FileName)) ? start : FindRoot(Path.GetDirectoryName(start));

    /// <summary>
    /// The game of the project in a folder, or what's wrong with its file, said so that the person who wrote it knows
    /// what to change.
    /// </summary>
    public static (GameProfile? Profile, string? Problem) Read(string root)
    {
        string file = Path.Combine(root, FileName);
        try
        {
            var json = JsonFiles.Parse(File.ReadAllText(file));
            if (json.ValueKind != JsonValueKind.Object)
            {
                return (null, $"{FileName} isn't an object.");
            }

            string? name = Text(json, "name");
            string? project = Text(json, "gameProject");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(project))
            {
                return (null, $"{FileName} needs \"name\" and \"gameProject\".");
            }

            string Full(string relative) => Path.GetFullPath(Path.Combine(root, relative));
            string?[] libraries = [Text(json, "libraryProject"), .. Texts(json, "libraryProjects")];
            string engine = Text(json, "engineFolder") ?? "../super";
            string? records = Text(json, "gameRecordFolder");
            string? skipCook = Text(json, "skipCookProperty");
            string prefix = Text(json, "envPrefix") ?? name;
            string? fields = Text(json, "fieldEditorProject");
            return (new GameProfile(
                Root: Path.GetFullPath(root),
                Name: name,
                Project: Full(project),
                ExeName: Text(json, "exeName") is { Length: > 0 } exe ? exe : Path.GetFileNameWithoutExtension(project),
                TargetFramework: Text(json, "targetFramework") is { Length: > 0 } framework ? framework : "net10.0",
                Libraries: [.. libraries.OfType<string>().Distinct().Select(Full)],
                SourceFolders: [.. Texts(json, "sourceFolders").Select(Full)],
                SourceExcludes: [.. Texts(json, "sourceExcludes").Select(Full)],
                EngineFolder: engine.Length > 0 ? Full(engine) : null,
                StartArguments: [.. Starts(json)],
                SceneArguments: SceneStart(json),
                RecordFolder: string.IsNullOrWhiteSpace(records) ? null : Full(records),
                FastBuild: Property(json, "fastBuild") is not { ValueKind: JsonValueKind.False },
                SkipCookProperty: string.IsNullOrWhiteSpace(skipCook) ? null : skipCook,
                SavesVariable: $"{prefix.ToUpperInvariant()}_SAVE_FOLDER",
                FieldEditorProject: string.IsNullOrWhiteSpace(fields) ? null : Full(fields)), null);
        }
        catch (JsonException exception)
        {
            return (null, $"{FileName} isn't readable JSON, at line {exception.LineNumber + 1}.");
        }
        catch (Exception exception) when (TextFiles.IsFailure(exception) || exception is ArgumentException or NotSupportedException)
        {
            return (null, $"{FileName} couldn't be read: {exception.Message}");
        }
    }

    /// <summary>
    /// The arguments for a quick start, which is how the launcher starts a game unless told otherwise, or for the
    /// usual start in a game that has no quick one.
    /// </summary>
    private static IEnumerable<string> Starts(JsonElement json) =>
        Property(json, "starts") is { ValueKind: JsonValueKind.Object } starts
            ? Texts(starts, Property(starts, "quickStart") is { ValueKind: JsonValueKind.Array } ? "quickStart" : "normal")
            : [];

    /// <summary>The arguments that open one scene, or null when there are none or they don't say where its name goes.</summary>
    private static string[]? SceneStart(JsonElement json) =>
        Property(json, "starts") is { ValueKind: JsonValueKind.Object } starts
            && Texts(starts, "scene").ToArray() is var arguments && arguments.Any(argument => argument.Contains(ScenePlace))
                ? arguments
                : null;

    /// <summary>A property by its name, whatever case it's written in, as the launcher reads them.</summary>
    private static JsonElement? Property(JsonElement json, string name) => json.EnumerateObject()
        .Where(property => property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        .Select(property => (JsonElement?)property.Value)
        .FirstOrDefault();

    private static string? Text(JsonElement json, string name) =>
        Property(json, name) is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

    private static IEnumerable<string> Texts(JsonElement json, string name) =>
        Property(json, name) is { ValueKind: JsonValueKind.Array } list
            ? list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!)
            : [];
}
