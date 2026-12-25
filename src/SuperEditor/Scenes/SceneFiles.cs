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
    private readonly Dictionary<string, (FileStamp Stamp, SceneReading Reading)> _read = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads the scene of this name. While its file can't be read as one, it's <paramref name="last"/> that's laid
    /// out, the scene it last held.
    /// </summary>
    public SceneFiles(SceneFolder folder, string name, Scene? last)
    {
        _folder = folder;
        _name = name;
        var problems = new List<string>();
        Scene = Read(name).Scene ?? last;
        if (IsMissing(name))
        {
            problems.Add($"{FileName(name)}: there's no such file in {folder.Root}.");
        }

        var unplaced = new List<Unplaced>();
        Placed = Scene is null ? [] : ScenePlacement.Of(Scene, name, placed => Read(placed).Scene, unplaced.Add);
        problems.AddRange(unplaced.Select(Describe));
        foreach (var (file, read) in _read.OrderBy(pair => pair.Key != name).ThenBy(pair => pair.Key, StringComparer.Ordinal))
        {
            problems.AddRange(read.Reading.Problems.Select(problem => $"{FileName(file)}:{problem.Line}: {problem.Message}"));
        }

        Problems = problems;
        Own = [.. Read(name).Problems.Concat(unplaced.Where(IsOwn).Select(InThisFile)).OrderBy(problem => problem.Line)];
    }

    /// <summary>The open scene, or null when its file has never been readable.</summary>
    public Scene? Scene { get; }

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
    public bool Changed() => _read.Any(file => FileStamp.Of(_folder.FileOf(file.Key)) != file.Value.Stamp);

    /// <summary>What a scene's file holds, read only the first time it's asked for.</summary>
    private SceneReading Read(string name)
    {
        if (!_read.TryGetValue(name, out var read))
        {
            read = ReadFile(_folder.FileOf(name));
            _read[name] = read;
        }

        return read.Reading;
    }

    /// <summary>Whether a scene that was read had no file.</summary>
    private bool IsMissing(string name) => _read[name].Stamp == FileStamp.Missing;

    private static (FileStamp Stamp, SceneReading Reading) ReadFile(string file)
    {
        try
        {
            // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
            var stamp = FileStamp.Of(file);
            return (stamp, stamp == FileStamp.Missing ? new SceneReading(null, []) : SceneReader.Read(File.ReadAllBytes(file)));
        }
        catch (Exception e) when (TextFiles.IsFailure(e))
        {
            return (FileStamp.Unread, new SceneReading(null, [new SceneProblem(1, $"The file couldn't be read: {e.Message}")]));
        }
    }

    /// <summary>
    /// Whether a scene that couldn't be laid out is a mistake in this file: one that's missing where it's placed, and a
    /// loop in every scene that's part of it. One that couldn't be read has its mistake in its own file.
    /// </summary>
    private bool IsOwn(Unplaced unplaced) =>
        unplaced.Loops ? unplaced.Entity.PlacedScene == _name : IsInThisFile(unplaced) && IsMissing(unplaced.Entity.PlacedScene!);

    /// <summary>The same as a mistake of the entity in this file that leads there.</summary>
    private SceneProblem InThisFile(Unplaced unplaced)
    {
        string entity = ScenePlacement.Find(Placed, unplaced.Key)!.Owner;
        return new SceneProblem(Scene!.Find(entity)!.Line, Message(unplaced), entity);
    }

    // An entity inside a placed scene is in another file, which its key says and a line of this file wouldn't.
    private string Describe(Unplaced unplaced) =>
        $"{FileName(_name)}{(IsInThisFile(unplaced) ? $":{unplaced.Entity.Line}" : "")}: {Message(unplaced)}";

    private string Message(Unplaced unplaced)
    {
        string placed = unplaced.Entity.PlacedScene!;
        string why = unplaced.Loops ? "is the scene it's in, so it would never end" : IsMissing(placed) ? "isn't among the scenes" : "couldn't be read";
        return $"\"{(IsInThisFile(unplaced) ? unplaced.Entity.Name : unplaced.Key)}\" places {placed}, which {why}.";
    }

    private static bool IsInThisFile(Unplaced unplaced) => unplaced.Key == unplaced.Entity.Path;

    private static string FileName(string scene) => scene + SceneFolder.Extension;
}
