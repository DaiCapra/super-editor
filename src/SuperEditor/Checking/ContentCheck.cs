using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Logging;
using SuperEditor.Play;
using SuperEditor.Records;

namespace SuperEditor.Checking;

/// <summary>
/// Has the project's game look at its own content: builds it when its sources changed, runs it without a window with
/// <c>--check-content</c>, and keeps the mistakes it prints. The same run writes the schemas. So it's the game that says
/// what's right, and the editor has no rules of its own. Nothing here waits: <see cref="Update"/> is called every tick
/// and moves things on.
/// </summary>
public sealed class ContentCheck : IGameRuns, IDisposable
{
    /// <summary>What Super takes to check a game's content. A Super from before it had this would open the game's window instead.</summary>
    private const string Option = "--check-content";

    /// <summary>How long the game gets to load its content.</summary>
    private static readonly TimeSpan RunLimit = TimeSpan.FromMinutes(2);

    private readonly GamePlay _play;
    private readonly ProjectFolder? _project;
    private readonly ProgramOutput _output;

    /// <summary>What the game printed, where its mistakes are, and what it wrote to its error output.</summary>
    private readonly ConcurrentQueue<string> _printed = new();
    private readonly ConcurrentQueue<string> _errors = new();

    private Step _step;
    private bool _forSchemas;
    private Task<string>? _stamp;
    private string _builtStamp = "";
    private IRunningProgram? _running;
    private long _startedAt;
    private Dictionary<string, string> _schemasBefore = [];

    /// <summary>Everything the last check found, with what its place in the file had then.</summary>
    private IReadOnlyList<Found> _found = [];

    /// <summary>The problems by their file, as a form asks for those of one for each of its fields.</summary>
    private ILookup<string?, ContentProblem> _byFile = Array.Empty<ContentProblem>().ToLookup(problem => problem.File);

    /// <summary>The files with problems as they were when last looked at.</summary>
    private readonly Dictionary<string, FileStamp> _seen = new(StringComparer.Ordinal);

    /// <param name="play">The game, which is built and run here as it is there. The two take turns.</param>
    /// <param name="session">What has the project open whose files the problems are in.</param>
    public ContentCheck(GamePlay play, SceneSession session)
    {
        _play = play;
        _project = session.Folder is { } scenes ? ProjectFolder.Of(scenes) : null;
        _output = new ProgramOutput(play.Log, play.Profile?.Root);
        play.Taken = () => _step is Step.Building or Step.Running;
    }

    private enum Step
    {
        None,

        /// <summary>Looking for what changed since the last build, and waiting for a build of Play's to end.</summary>
        Looking,
        Building,
        Running,
    }

    public bool Running => _step != Step.None;

    /// <summary>Why nothing can be checked, or null when it can.</summary>
    public string? Unavailable => _play.Unavailable;

    /// <summary>What the last run came to, or null before any has ended.</summary>
    public CommandResult? Answer { get; private set; }

    /// <summary>How many runs have ended.</summary>
    public int Finished { get; private set; }

    /// <summary>What the last run found and nobody has changed since. A change may not have fixed it, which only another check can tell.</summary>
    public IReadOnlyList<ContentProblem> Problems
    {
        get;
        private set
        {
            field = value;
            _byFile = value.ToLookup(problem => problem.File);
        }
    } = [];

    /// <summary>The problems in one file, by its path from the project's folder.</summary>
    public IEnumerable<ContentProblem> Of(string file) => _byFile[file];

    public CommandResult Check() => Begin(forSchemas: false);

    public CommandResult RefreshSchemas() => Begin(forSchemas: true);

    /// <summary>Moves on from whatever has finished since the last call.</summary>
    public void Update()
    {
        if (_step == Step.None || _play.Profile is not { } profile)
        {
            return;
        }

        _output.Drain();
        switch (_step)
        {
            case Step.Looking when _stamp is { IsCompleted: true } stamp && _play.State != PlayState.Building:
                _stamp = null;
                Build(profile, stamp.IsCompletedSuccessfully ? stamp.Result : "");
                break;
            case Step.Building when _running is { HasExited: true } build:
                _running = null;
                Built(profile, build.ExitCode);
                break;
            case Step.Running when _running is { HasExited: true } game:
                _running = null;
                Ran(profile, game.ExitCode);
                break;
            case Step.Running when _running is { } game && Stopwatch.GetElapsedTime(_startedAt) > RunLimit:
                _running = null;
                Task.Run(game.Kill);
                End(false, $"{profile.Name} was stopped, as it was still loading its content after {RunLimit.TotalMinutes:0} minutes.", []);
                break;
        }
    }

    /// <summary>
    /// Leaves out the problems whose field has another value by now, or whose file is gone, and has them back when that
    /// is undone.
    /// </summary>
    public void Refresh()
    {
        bool changed = false;
        foreach (string file in _seen.Keys.ToList())
        {
            var stamp = FileStamp.Of(_project!.FileOf(file));
            changed |= _seen[file] != stamp;
            _seen[file] = stamp;
        }

        if (changed)
        {
            var values = _seen.Keys.ToDictionary(file => file, Read);
            Problems = [.. _found.Where(found => found.Problem.File is not { } file || !values.TryGetValue(file, out var now) || found.Stands(now)).Select(found => found.Problem)];
        }
    }

    /// <summary>Ends a build or a game that's still running with the editor.</summary>
    public void Dispose() => _running?.Kill();

    private CommandResult Begin(bool forSchemas)
    {
        if (_play.Profile is not { } profile)
        {
            return new CommandResult(false, _play.Unavailable!);
        }

        if (Running)
        {
            return new CommandResult(false, $"{profile.Name} is being checked already.");
        }

        _forSchemas = forSchemas;
        _output.ClearProblems();
        _printed.Clear();
        _errors.Clear();
        _step = Step.Looking;
        _stamp = Task.Run(() => SourceStamp.Of(profile));
        return new CommandResult(true, forSchemas ? $"Having {profile.Name} write its schemas…" : $"Checking the content of {profile.Name}…");
    }

    private void Build(GameProfile profile, string stamp)
    {
        _builtStamp = stamp;
        if (GameBuild.IsCurrent(profile, stamp))
        {
            Run(profile);
        }
        else if (_play.State != PlayState.Stopped)
        {
            End(false, $"{profile.Name} has changed since it was built, and it can't be built while it plays. Stop it first.", []);
        }
        else
        {
            Start(Step.Building, GameBuild.Command(profile), line => _output.Add(LogKind.Build, line), null, $"Building {profile.Name}…");
        }
    }

    private void Built(GameProfile profile, int code)
    {
        if (code == 0)
        {
            GameBuild.KeepStamp(profile, _builtStamp);
            Run(profile);
            return;
        }

        // The build reads the content too, and stops at a file that isn't JSON. That's a mistake in the content as any other.
        var problems = _output.Problems.Select(line => InProject(profile, ContentProblem.FromBuild(line)) ?? new ContentProblem(null, null, line)).ToList();
        End(false, problems.Count > 0 && problems.All(problem => problem.File is not null) ? Count(profile, problems.Count) : "The build failed.", problems);
    }

    private void Run(GameProfile profile)
    {
        string exe = profile.Exe(GameBuild.Configuration);
        if (!File.Exists(exe))
        {
            End(false, $"The build made no game: there's no {profile.FromRoot(exe)}, where {GameProfile.FileName} says it's built.", []);
        }
        else if (!Knows(exe))
        {
            End(false, $"{profile.Name} is built with a Super that can't check content yet. It needs one that takes {Option}.", []);
        }
        else
        {
            _schemasBefore = Schemas();
            _startedAt = Stopwatch.GetTimestamp();
            Start(
                Step.Running,
                new ProgramCommand(exe, [Option], profile.Root, new Dictionary<string, string?> { ["DOTNET_TieredCompilation"] = "1" }),
                _printed.Enqueue,
                line =>
                {
                    _errors.Enqueue(line);
                    _output.Add(LogKind.Game, line);
                },
                $"{profile.Name} is loading its content…");
        }
    }

    private void Ran(GameProfile profile, int code)
    {
        string[] printed = [.. _printed.Where(line => !string.IsNullOrWhiteSpace(line))];
        string? stopped = _errors.FirstOrDefault(line => line.StartsWith("The game stopped while it was loading", StringComparison.Ordinal));
        var problems = code == 0 ? [] : Mistakes(printed);
        if (stopped is not null)
        {
            problems.Add(new ContentProblem(null, null, stopped));
        }

        if (code is not (0 or 1) || (code == 1 && problems.Count == 0))
        {
            string[] last = [.. (_errors.IsEmpty ? printed : [.. _errors]).Where(line => !string.IsNullOrWhiteSpace(line)).Take(6)];
            End(false, $"{profile.Name} stopped with exit code {code} before its content was checked.", [.. last.Select(line => new ContentProblem(null, null, line.Trim()))]);
        }
        else if (_forSchemas)
        {
            Refreshed(profile, problems, stopped is not null);
        }
        else if (problems.Count > 0)
        {
            End(false, Count(profile, problems.Count), problems);
        }
        else
        {
            End(true, Clean(printed) ?? $"No mistakes in the content of {profile.Name}.", []);
        }
    }

    /// <summary>
    /// The mistakes among what the game printed. They come together at the end, after anything the game printed itself
    /// while it loaded, and a few name no file.
    /// </summary>
    private List<ContentProblem> Mistakes(string[] printed)
    {
        var read = printed.Select(line => ContentProblem.FromGame(line, NameOf) ?? new ContentProblem(null, null, line)).ToList();
        return [.. read.SkipWhile(problem => problem.File is null)];
    }

    /// <summary>Says which schemas are other than they were. Mistakes in the content don't keep them from being written.</summary>
    private void Refreshed(GameProfile profile, List<ContentProblem> problems, bool stopped)
    {
        var now = Schemas();
        string[] written = [.. now.Where(schema => !_schemasBefore.TryGetValue(schema.Key, out string? before) || before != schema.Value).Select(schema => schema.Key).Order(StringComparer.Ordinal)];
        string? refused = _errors.FirstOrDefault(line => line.StartsWith("The schemas couldn't be written", StringComparison.Ordinal));
        string also = problems.Count > 0 ? $" {Count(profile, problems.Count)}" : "";
        if (stopped)
        {
            End(false, $"The schemas weren't written, as {profile.Name} stopped while it was loading.", problems);
        }
        else if (refused is not null)
        {
            End(false, refused, problems);
        }
        else if (now.Count == 0)
        {
            End(false, $"{profile.Name} wrote no schemas to {RecordFolder.SchemasFolder}. It writes one for each catalog it loads.{also}", problems);
        }
        else
        {
            End(true, (written.Length > 0 ? $"Wrote {string.Join(", ", written)}." : "The schemas were up to date.") + also, problems);
        }
    }

    private void Start(Step step, ProgramCommand command, Action<string> onLine, Action<string>? onError, string status)
    {
        try
        {
            _running = _play.Programs.Start(command, onLine, onError);
        }
        catch (ProgramNotStarted exception)
        {
            End(false, $"Couldn't start {Path.GetFileName(command.FileName)}. {exception.Message}", []);
            return;
        }

        _step = step;
        _play.Log.Add(LogKind.Editor, status);
    }

    /// <summary>Ends the run with an answer, which has each problem on a line of its own under what sums it up.</summary>
    private void End(bool ok, string said, IReadOnlyList<ContentProblem> problems)
    {
        _step = Step.None;
        _seen.Clear();
        foreach (string file in problems.Select(problem => problem.File).OfType<string>().Distinct().Where(file => _project is not null && File.Exists(_project.FileOf(file))))
        {
            _seen[file] = FileStamp.Of(_project!.FileOf(file));
        }

        var values = _seen.Keys.ToDictionary(file => file, Read);
        _found = [.. problems.Select(problem => new Found(problem, problem.File is { } file ? values.GetValueOrDefault(file) : null))];
        Problems = problems;
        Answer = new CommandResult(ok, string.Join('\n', problems.Select(problem => problem.ToString()).Prepend(said)));
        _play.Log.AddLines(LogKind.Editor, Answer.Text, problem: !ok);
        Finished++;
    }

    /// <summary>What a file holds now, or null when it can't be read as JSON.</summary>
    private JsonElement? Read(string file)
    {
        try
        {
            return JsonFiles.Parse(TextFiles.Read(_project!.FileOf(file)));
        }
        catch (Exception e) when (SchemaFile.Unreadable(e))
        {
            return null;
        }
    }

    /// <summary>The text of each schema by its file's name in the project.</summary>
    private Dictionary<string, string> Schemas()
    {
        var schemas = new Dictionary<string, string>(StringComparer.Ordinal);
        if (_project is not null)
        {
            string folder = _project.FileOf(RecordFolder.SchemasFolder);
            TextFiles.Try(() =>
            {
                foreach (string file in Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json") : [])
                {
                    schemas[_project.NameOf(file)] = File.ReadAllText(file);
                }
            });
        }

        return schemas;
    }

    /// <summary>What the project calls a file the game names from its content folder. One the project doesn't have keeps its name.</summary>
    private string NameOf(string file)
    {
        string name = RecordFolder.ContentFolder + "/" + file;
        return _project is not null && File.Exists(Path.Combine(_project.Root, name)) ? name : file;
    }

    /// <summary>The same for a file the build names from the game's folder, which needn't be the project's.</summary>
    private ContentProblem? InProject(GameProfile profile, ContentProblem? problem) => problem is null || _project is null
        ? problem
        : problem with { File = _project.NameOf(Path.Combine(profile.Root, problem.File!)) };

    /// <summary>Whether the game is built with a Super that has the option. One that hasn't takes no notice of it and plays.</summary>
    private static bool Knows(string exe)
    {
        bool knows = false;
        TextFiles.Try(() => knows = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(exe)!, "Super.dll")).AsSpan().IndexOf(Encoding.Unicode.GetBytes(Option)) >= 0);
        return knows;
    }

    /// <summary>What the game says when nothing is wrong, which names what it looked at.</summary>
    private static string? Clean(string[] printed) => printed.LastOrDefault(line =>
        line.StartsWith("No mistakes in ", StringComparison.Ordinal) || line.StartsWith("The game loads no data", StringComparison.Ordinal));

    private static string Count(GameProfile profile, int problems) =>
        $"{profile.Name} has {problems} {(problems == 1 ? "problem" : "problems")} in its content.";

    /// <summary>A problem, and what its file had when it was found.</summary>
    private sealed class Found(ContentProblem problem, JsonElement? then)
    {
        public ContentProblem Problem => problem;

        /// <summary>Whether what it's about is as it was.</summary>
        public bool Stands(JsonElement? now)
        {
            if (now is null || then is null)
            {
                return now is null && then is null;
            }

            // An item that's wrong is known by its list, as the ones before it can come and go.
            string? field = problem.Field?.Split('[')[0];
            string? was = At(then, field);
            bool known = was is not null || problem.Text.EndsWith(" is missing", StringComparison.Ordinal);
            return known ? JsonValues.Same(was, At(now, field)) : JsonValues.Same(then.Value.GetRawText(), now.Value.GetRawText());
        }

        private static string? At(JsonElement? values, string? field) => field is null ? null : RecordSubject.At(values, field)?.GetRawText();
    }
}
