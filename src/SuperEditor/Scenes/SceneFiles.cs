namespace SuperEditor.Scenes;

/// <summary>
/// The open scene's file and those of every scene it places, as they read at one moment: the scene, where everything
/// in it stands and what's wrong with the files. They're read again by making another of these, when
/// <see cref="Changed"/> says there's something new to read.
/// </summary>
internal sealed class SceneFiles
{
    private readonly SceneFolder _folder;
    private readonly string _name;
    private readonly Dictionary<string, ReadScene> _read = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads the scene of this name. While its file can't be read as one, it's <paramref name="last"/> that's laid
    /// out, the scene it last held.
    /// </summary>
    public SceneFiles(SceneFolder folder, string name, Scene? last)
    {
        _folder = folder;
        _name = name;
        var problems = new List<string>();
        var open = Read(name);
        if (open.Missing)
        {
            problems.Add($"{FileName(name)}: there's no such file in {folder.Root}.");
        }

        Scene = open.Scene ?? last;
        Placed = Scene is null ? [] : ScenePlacement.Of(Scene, name, placed => Read(placed).Scene, unplaced => problems.Add(Describe(unplaced)));
        foreach (var (file, read) in _read.OrderBy(pair => pair.Key != name).ThenBy(pair => pair.Key, StringComparer.Ordinal))
        {
            problems.AddRange(read.Problems.Select(problem => $"{FileName(file)}:{problem.Line}: {problem.Message}"));
        }

        Problems = problems;
    }

    /// <summary>The open scene, or null when its file has never been readable.</summary>
    public Scene? Scene { get; }

    /// <summary>Where everything in the scene stands, with placed scenes laid out.</summary>
    public IReadOnlyList<PlacedEntity> Placed { get; }

    /// <summary>What's wrong with the files, each as <c>file:line: problem</c>.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>Whether any of the files changed since it was read.</summary>
    public bool Changed()
    {
        foreach (var (name, read) in _read)
        {
            if (FileStamp.Of(_folder.FileOf(name)) != read.Stamp)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What a scene's file holds, read only the first time it's asked for.</summary>
    private ReadScene Read(string name)
    {
        if (!_read.TryGetValue(name, out var read))
        {
            read = ReadFile(_folder.FileOf(name));
            _read[name] = read;
        }

        return read;
    }

    private static ReadScene ReadFile(string file)
    {
        try
        {
            // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
            var stamp = FileStamp.Of(file);
            var reading = stamp == FileStamp.Missing ? new SceneReading(null, []) : SceneReader.Read(File.ReadAllBytes(file));
            return new ReadScene(stamp, reading.Scene, reading.Problems);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new ReadScene(FileStamp.Unread, null, [new SceneProblem(1, $"The file couldn't be read: {e.Message}")]);
        }
    }

    private string Describe(Unplaced unplaced)
    {
        string placed = unplaced.Entity.PlacedScene!;
        string why = unplaced.Loops
            ? $"places {placed}, which is the scene it's in, so it would never end."
            : Read(placed).Missing ? $"places {placed}, which isn't among the scenes." : $"places {placed}, which couldn't be read.";

        // An entity inside a placed scene is in another file, which its key says and a line of this file wouldn't.
        return unplaced.Key == unplaced.Entity.Path
            ? $"{FileName(_name)}:{unplaced.Entity.Line}: \"{unplaced.Entity.Name}\" {why}"
            : $"{FileName(_name)}: \"{unplaced.Key}\" {why}";
    }

    private static string FileName(string scene) => scene + SceneFolder.Extension;

    private sealed record ReadScene(FileStamp Stamp, Scene? Scene, IReadOnlyList<SceneProblem> Problems)
    {
        public bool Missing => Stamp == FileStamp.Missing;
    }

    /// <summary>When a file was last written and how long it is, which together say whether it changed.</summary>
    private readonly record struct FileStamp(DateTime Written, long Length)
    {
        public static FileStamp Missing { get; } = new(default, -1);

        /// <summary>The stamp of a file that was there and couldn't be read. No file has it, so it's read again.</summary>
        public static FileStamp Unread { get; } = new(default, -2);

        public static FileStamp Of(string file)
        {
            var info = new FileInfo(file);
            return info.Exists ? new FileStamp(info.LastWriteTimeUtc, info.Length) : Missing;
        }
    }
}
