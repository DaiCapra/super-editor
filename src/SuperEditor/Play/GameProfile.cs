using System.Text.Json;

namespace SuperEditor.Play;

/// <summary>
/// What a project says about its game in <c>launcher.json</c>, at the project's root: the file the launcher reads
/// too, so a game that plays from there plays from here. Only what the editor uses is read. Every path is a full one.
/// </summary>
public sealed class GameProfile
{
    public const string FileName = "launcher.json";

    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>The project's folder, which holds the file.</summary>
    public required string Root { get; init; }

    /// <summary>What the game is called.</summary>
    public required string Name { get; init; }

    /// <summary>The project file that builds the game.</summary>
    public required string Project { get; init; }

    /// <summary>The program's name without an extension.</summary>
    public required string ExeName { get; init; }

    public string TargetFramework { get; init; } = "net10.0";

    /// <summary>The project files of what the game is built from besides itself.</summary>
    public IReadOnlyList<string> Libraries { get; init; } = [];

    /// <summary>Folders besides the projects' own whose files go into a build, such as the game's data.</summary>
    public IReadOnlyList<string> SourceFolders { get; init; } = [];

    /// <summary>Folders inside those that no build reads.</summary>
    public IReadOnlyList<string> SourceExcludes { get; init; } = [];

    /// <summary>The Super checkout the game builds against, or null when it uses a package.</summary>
    public string? EngineFolder { get; init; }

    /// <summary>What the game is started with to go straight into play, past any menu it has.</summary>
    public IReadOnlyList<string> StartArguments { get; init; } = [];

    /// <summary>Where the game saves the videos it records of itself, or null for a game that records none.</summary>
    public string? RecordFolder { get; init; }

    /// <summary>The folder the game's project is in.</summary>
    public string GameFolder => Path.GetDirectoryName(Project)!;

    /// <summary>The folder a build leaves the game in.</summary>
    public string OutputFolder(string configuration) => Path.Combine(GameFolder, "bin", configuration, TargetFramework);

    /// <summary>The program a build makes.</summary>
    public string Exe(string configuration) =>
        Path.Combine(OutputFolder(configuration), ExeName + (OperatingSystem.IsWindows() ? ".exe" : ""));

    /// <summary>A path as the project would write it: from its root, with forward slashes.</summary>
    public string FromRoot(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

    /// <summary>The first folder from <paramref name="start"/> upwards that holds the file, or null when none does.</summary>
    public static string? FindRoot(string start)
    {
        for (var folder = new DirectoryInfo(Path.GetFullPath(start)); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, FileName)))
            {
                return folder.FullName;
            }
        }

        return null;
    }

    /// <summary>
    /// The game of the project in a folder, or what's wrong with its file, said so that the person who wrote it knows
    /// what to change.
    /// </summary>
    public static (GameProfile? Profile, string? Problem) Read(string root)
    {
        string file = Path.Combine(root, FileName);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file), Lenient);
            var json = document.RootElement;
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
            return (new GameProfile
            {
                Root = Path.GetFullPath(root),
                Name = name,
                Project = Full(project),
                ExeName = Text(json, "exeName") is { Length: > 0 } exe ? exe : Path.GetFileNameWithoutExtension(project),
                TargetFramework = Text(json, "targetFramework") is { Length: > 0 } framework ? framework : "net10.0",
                Libraries = [.. libraries.OfType<string>().Distinct().Select(Full)],
                SourceFolders = [.. Texts(json, "sourceFolders").Select(Full)],
                SourceExcludes = [.. Texts(json, "sourceExcludes").Select(Full)],
                EngineFolder = engine.Length > 0 ? Full(engine) : null,
                StartArguments = Starts(json),
                RecordFolder = string.IsNullOrWhiteSpace(records) ? null : Full(records),
            }, null);
        }
        catch (JsonException exception)
        {
            return (null, $"{FileName} isn't readable JSON, at line {exception.LineNumber + 1}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return (null, $"{FileName} couldn't be read: {exception.Message}");
        }
    }

    /// <summary>
    /// The arguments for a quick start, which is how the launcher starts a game unless told otherwise, or for the
    /// usual start in a game that has no quick one.
    /// </summary>
    private static string[] Starts(JsonElement json)
    {
        if (Property(json, "starts") is not { ValueKind: JsonValueKind.Object } starts)
        {
            return [];
        }

        return Property(starts, "quickStart") is { ValueKind: JsonValueKind.Array } ? [.. Texts(starts, "quickStart")] : [.. Texts(starts, "normal")];
    }

    /// <summary>A property by its name, whatever case it's written in, as the launcher reads them.</summary>
    private static JsonElement? Property(JsonElement json, string name)
    {
        foreach (var property in json.EnumerateObject())
        {
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }

    private static string? Text(JsonElement json, string name) =>
        Property(json, name) is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

    private static IEnumerable<string> Texts(JsonElement json, string name) =>
        Property(json, name) is { ValueKind: JsonValueKind.Array } list
            ? list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!)
            : [];
}
