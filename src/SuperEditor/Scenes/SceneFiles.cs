using SuperEditor.Files;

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
    private readonly Dictionary<string, SceneFile> _read = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads the scene of this name. While its file can't be read as one, it's <paramref name="last"/> that's laid
    /// out, the scene it last held.
    /// </summary>
    public SceneFiles(SceneFolder folder, string name, Scene? last)
    {
        _folder = folder;
        _name = name;
        var problems = new List<string>();
        var own = ReadFile(name);
        _read[name] = own;
        Scene = own.Reading.Scene ?? last;
        if (own.IsMissing)
        {
            problems.Add($"{FileName(name)}: there's no such file in {folder.Root}.");
        }

        Whole = Scene is null ? null : new WholeScene(name, Scene, Placeable);
        Placed = Whole is null ? [] : ScenePlacement.Of(Whole);
        var unplaced = Whole?.Unplaced ?? [];
        problems.AddRange(unplaced.Select(Describe));
        foreach (string file in _read.Keys.OrderBy(file => file != name).ThenBy(file => file, StringComparer.Ordinal))
        {
            problems.AddRange(In(file).Select(problem => $"{FileName(file)}:{problem.Line}: {problem.Message}"));
        }

        Problems = problems;
        Own = [.. In(name).Concat(unplaced.Where(IsOwn).Select(InThisFile)).OrderBy(problem => problem.Line)];
    }

    /// <summary>The open scene, or null when its file has never been readable.</summary>
    public Scene? Scene { get; }

    /// <summary>The open scene with every scene it places laid in it, or null when there's none.</summary>
    public WholeScene? Whole { get; }

    /// <summary>Where everything in the scene stands, with placed scenes laid out.</summary>
    public IReadOnlyList<PlacedEntity> Placed { get; }

    /// <summary>What's wrong with the files, each as <c>file:line: problem</c>.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>
    /// The mistakes in the scene's own file, by line. One in a scene it places is that scene's, so whoever looks at every
    /// scene finds each mistake once.
    /// </summary>
    public IReadOnlyList<SceneProblem> Own { get; }

    /// <summary>Whether any of the files changed since it was read.</summary>
    public bool Changed() => _read.Any(file =>
        FileStamp.Of(_folder.FileOf(file.Key)) != file.Value.Stamp || (file.Value.OtherCase && _folder.IsNamed(file.Key)));

    /// <summary>
    /// What the file of a placed scene holds, read only the first time it's asked for, or null when there's no scene by
    /// that name.
    /// </summary>
    private SceneReading? Placeable(string name)
    {
        if (!_read.TryGetValue(name, out var read))
        {
            read = ReadFile(name);
            if (!read.IsMissing && !_folder.IsNamed(name))
            {
                read = new SceneFile(read.Stamp, new SceneReading(null, []), OtherCase: true);
            }

            _read[name] = read;
        }

        return read.IsMissing || read.OtherCase ? null : read.Reading;
    }

    private SceneFile ReadFile(string name)
    {
        string file = _folder.FileOf(name);
        try
        {
            // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
            var stamp = FileStamp.Of(file);
            var reading = stamp == FileStamp.Missing ? new SceneReading(null, []) : SceneReader.Read(File.ReadAllBytes(file));
            return new SceneFile(stamp, reading.Scene is { } scene ? reading with { Problems = [.. reading.Problems, .. SceneNames.Problems(name, scene)] } : reading);
        }
        catch (Exception e) when (TextFiles.IsFailure(e))
        {
            return new SceneFile(FileStamp.Unread, new SceneReading(null, [new SceneProblem(1, $"The file couldn't be read: {e.Message}")]));
        }
    }

    /// <summary>
    /// The mistakes that are in one scene's file. How it places others is only looked at in what it holds now, and not in
    /// what it last held while it can't be read.
    /// </summary>
    private IEnumerable<SceneProblem> In(string scene)
    {
        var reading = _read[scene].Reading;
        var placing = reading.Scene is null || Whole is null ? [] : Whole.Problems.Where(problem => problem.Scene == scene).Select(problem => problem.Problem);
        return reading.Problems.Concat(placing).OrderBy(problem => problem.Line);
    }

    /// <summary>
    /// Whether a scene that couldn't be laid out is a mistake in this file: one that's missing where it's placed, and a
    /// loop in every scene that's part of it. One that couldn't be read has its mistake in its own file.
    /// </summary>
    private bool IsOwn(Unplaced unplaced) =>
        unplaced.Loops ? unplaced.Entity.PlacedScene == _name : IsInThisFile(unplaced) && _read[unplaced.Entity.PlacedScene!] is { IsMissing: true } or { OtherCase: true };

    /// <summary>The same as a mistake of the entity in this file that leads there.</summary>
    private SceneProblem InThisFile(Unplaced unplaced) =>
        new(Scene!.Find(unplaced.Owner)!.PlacedLine, Message(unplaced), unplaced.Owner);

    // An entity inside a placed scene is in another file, which its way says and a line of this file wouldn't.
    private string Describe(Unplaced unplaced) =>
        $"{FileName(_name)}{(IsInThisFile(unplaced) ? $":{unplaced.Entity.PlacedLine}" : "")}: {Message(unplaced)}";

    private string Message(Unplaced unplaced)
    {
        string placed = unplaced.Entity.PlacedScene!;
        string why = unplaced.Loops ? $"is the {SceneNames.WordFor(placed)} it's in, so it would never end" : _read[placed] switch
        {
            { OtherCase: true } => $"isn't among the {SceneNames.WordFor(placed)}s, as a name's case counts",
            { IsMissing: true } => $"isn't among the {SceneNames.WordFor(placed)}s",
            _ => "couldn't be read",
        };
        return $"\"{(IsInThisFile(unplaced) ? unplaced.Entity.Name : unplaced.Way)}\" places {placed}, which {why}.";
    }

    private static bool IsInThisFile(Unplaced unplaced) => unplaced.Way == unplaced.Entity.Path;

    private static string FileName(string scene) => SceneFolder.FileNameOf(scene);

    /// <summary>A scene's file as it was read.</summary>
    /// <param name="OtherCase">Whether the file that was found is called this in another case only, so it's another scene's.</param>
    private sealed record SceneFile(FileStamp Stamp, SceneReading Reading, bool OtherCase = false)
    {
        public bool IsMissing => Stamp == FileStamp.Missing;
    }
}
