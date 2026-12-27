using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Logging;
using SuperEditor.Play;
using SuperEditor.Records;
using SuperEditor.Scenes;
using SuperEditor.Tasks;

namespace SuperEditor.Checking;

/// <summary>
/// Has the project's game look at its own content: builds it when its sources changed, runs it without a window with
/// <c>--check-content</c>, and keeps the mistakes it prints. The same run writes the schemas. So it's the game that says
/// what's right, and the editor has no rules of its own but those of <see cref="SceneCheck"/>, for scenes the game hasn't
/// looked at: <see cref="Unsaid"/> says which those are. Without a game the scenes are all that's checked. Nothing here
/// waits: <see cref="Update"/> is called every tick and moves things on.
/// </summary>
public sealed class ContentCheck : IGameRuns, IDisposable
{
    /// <summary>What Super takes to check a game's content. A Super from before it had this would open the game's window instead.</summary>
    private const string Option = "--check-content";

    /// <summary>What marks a component for scene files in a Super that reads those.</summary>
    private const string SceneMark = "SceneComponentAttribute";

    /// <summary>How long the game gets to load its content.</summary>
    private static readonly TimeSpan RunLimit = TimeSpan.FromMinutes(2);

    private readonly GamePlay _play;

    /// <summary>The project whose files the problems are in, and its scenes. There's one whenever there's anything to check.</summary>
    private readonly ProjectFolder _project;
    private readonly SceneFolder _scenes;
    private readonly ProgramOutput _output;
    private readonly GameBuilder _builder;
    private readonly DefenderExclusions _defender;

    /// <summary>What the game printed, where its mistakes are, and what it wrote to its error output.</summary>
    private readonly ConcurrentQueue<string> _printed = new();
    private readonly ConcurrentQueue<string> _errors = new();

    private Step _step;
    private bool _forSchemas;
    /// <summary>The stamp of the game's code as the run began, which is what its schemas are written from.</summary>
    private Task<string>? _code;

    /// <summary>The mistakes in the scenes, which are looked for while the game looks at the rest.</summary>
    private Task<IReadOnlyList<ContentProblem>>? _inScenes;

    /// <summary>Whether the game that runs is built with a Super that reads scenes, and so says what's wrong in them.</summary>
    private bool _readsScenes;

    /// <summary>Whether something was put right since the last run began.</summary>
    private bool _again;
    private IRunningProgram? _running;
    private BackgroundTask? _task;
    private bool _stopped;
    private long _startedAt;
    private Dictionary<string, string> _schemasBefore = [];

    /// <summary>Everything the last check found, with what its file had then, or null for a file that couldn't be read.</summary>
    private IReadOnlyList<(ContentProblem Problem, JsonElement? Then)> _found = [];

    /// <summary>The problems by their file, as a form asks for those of one for each of its fields.</summary>
    private ILookup<string?, ContentProblem> _byFile = Array.Empty<ContentProblem>().ToLookup(problem => problem.File);

    /// <summary>The files with problems as they were when last looked at.</summary>
    private Dictionary<string, FileStamp> _seen = [];

    /// <param name="play">The game, which is built and run here as it is there. The two take turns.</param>
    /// <param name="session">What has the project open whose files the problems are in.</param>
    public ContentCheck(GamePlay play, SceneSession session)
    {
        _play = play;
        _scenes = session.Folder!;
        _project = session.Folder is { } scenes ? ProjectFolder.Of(scenes) : null!;
        _output = new ProgramOutput(play.Log, play.Profile?.Root);

        // A launcher.json that can't be read is no reason to leave the game out. It's what has to be put right first.
        OnlyScenes = play.Profile is null && session.Folder is not null && GameProfile.FindRoot(_project.Root) is null;
        _builder = new GameBuilder(play, _output);
        _defender = new DefenderExclusions(play);
    }

    private enum Step
    {
        None,

        /// <summary>Building what changed since the last build, once any other build has ended.</summary>
        Building,
        Running,

        /// <summary>Looking at the scenes, where there's no game to look at anything.</summary>
        Scenes,
    }

    public bool Running => _step != Step.None;

    /// <summary>Whether the last run was the editor's own idea. What comes of it is there to see, and opens nothing.</summary>
    public bool ByItself { get; private set; }

    /// <summary>Whether there's no game, such as for a folder of scenes that's opened by itself, so the scenes are all that can be checked.</summary>
    public bool OnlyScenes { get; }

    /// <summary>Why nothing can be checked, or null when something can.</summary>
    public string? Unavailable => OnlyScenes ? null : _play.Unavailable;

    /// <summary>What the last run came to, or null before any has ended.</summary>
    public CommandResult? Answer { get; private set; }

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

    public CommandResult Check(bool forSchemas = false) => Begin(forSchemas, byItself: false);

    /// <summary>
    /// Has the schemas written because the game's code has changed. When that fails before the game has looked at its
    /// content, what the last check found stays.
    /// </summary>
    public void RefreshByItself()
    {
        // Before the first build there's no telling, and that build does.
        if (_play.Profile is { } profile && profile.Exe(GameBuild.Configuration) is var exe && (!File.Exists(exe) || Knows(exe))
            && Begin(forSchemas: true, byItself: true).Ok)
        {
            _play.Log.Add(LogKind.Editor, $"The code of {profile.Name} has changed since it wrote its schemas, so it writes them again.");
        }
    }

    /// <summary>
    /// Has the content checked once more after something in it was put right, as soon as nothing runs and the game
    /// doesn't play. However often it's asked for until then, that's one check.
    /// </summary>
    public void CheckAgain() => _again = true;

    private CommandResult Begin(bool forSchemas, bool byItself)
    {
        if (OnlyScenes && !forSchemas)
        {
            return BeginScenes(byItself);
        }

        if (_play.Profile is not { } profile)
        {
            return new CommandResult(false, _play.Unavailable!);
        }

        if (Running)
        {
            return new CommandResult(false, $"{profile.Name} is being checked already.");
        }

        (_forSchemas, ByItself, _again) = (forSchemas, byItself, false);
        _output.ClearProblems();
        _printed.Clear();
        _errors.Clear();
        _step = Step.Building;
        
        // Nobody asked for one of its own, so when only what changed doesn't build, that's left for the next Play.
        _builder.Begin(said => _play.Log.Add(LogKind.Editor, said), triesAll: !byItself);
        _code = GameBuild.LookAtCode(profile);
        return new CommandResult(true, forSchemas ? $"Having {profile.Name} write its schemas…" : $"Checking the content of {profile.Name}…");
    }

    private CommandResult BeginScenes(bool byItself)
    {
        if (Running)
        {
            return new CommandResult(false, "The scenes are being checked already.");
        }

        (_forSchemas, ByItself, _again) = (false, byItself, false);
        _step = Step.Scenes;
        _inScenes = Task.Run(() => SceneCheck.Of(_scenes, _project));
        return new CommandResult(true, "Checking the scenes…");
    }

    /// <summary>Moves on from whatever has finished since the last call, and says whether that has ended the run.</summary>
    public bool Update()
    {
        _defender.Update();
        if (_again && !Running && _play.State == PlayState.Stopped)
        {
            Begin(forSchemas: false, byItself: true);
        }

        if (_step == Step.Scenes && _inScenes is { IsCompleted: true } own)
        {
            string found = own.Result.Count == 0 ? "They have no mistakes." : $"They have {Counted(own.Result.Count)}.";
            End(own.Result.Count == 0, $"{_play.Unavailable} Only the scenes were checked. {found}", own.Result, looked: true);
            return true;
        }

        if (_step == Step.None || _play.Profile is not { } profile)
        {
            return false;
        }

        _output.Drain();
        switch (_step)
        {
            case Step.Building when _builder.Update() is { } built:
                Built(profile, built);
                break;
            case Step.Running when _stopped && _running is { HasExited: true }:
                _running = null;
                End(false, $"The check of {profile.Name} was stopped.", []);
                break;
            case Step.Running when _running is { HasExited: true } game && _inScenes is { IsCompleted: true } scenes:
                _running = null;
                Ran(profile, game.ExitCode, scenes.Result);
                break;
            case Step.Running when _running is { } game && Stopwatch.GetElapsedTime(_startedAt) > RunLimit:
                _running = null;
                Task.Run(game.Kill);
                End(false, $"{profile.Name} was stopped, as it was still loading its content after {RunLimit.TotalMinutes:0} minutes.", []);
                break;
        }

        return !Running;
    }

    /// <summary>
    /// Leaves out the problems whose field has another value by now, or whose file is gone, and has them back when that
    /// is undone.
    /// </summary>
    public void Refresh()
    {
        var seen = Stamps(_seen.Keys);
        if (seen.Any(file => file.Value != _seen[file.Key]))
        {
            _seen = seen;
            var now = Values();
            Problems = [.. _found.Where(found => Stands(found.Problem, found.Then, now.GetValueOrDefault(found.Problem.File ?? ""))).Select(found => found.Problem)];
        }
    }

    /// <summary>Ends a build or a game that's still running with the editor.</summary>
    public void Dispose()
    {
        _running?.Kill();
        _builder.Kill();
    }

    public CommandResult LeaveOutOfDefender(bool leaveOut) => _defender.Change(leaveOut);

    /// <summary>Whether Windows is still asking about Defender.</summary>
    internal bool AsksWindows => _defender.Running;

    /// <summary>What came of asking it.</summary>
    internal CommandResult? DefenderAnswer => _defender.Answer;

    private void Built(GameProfile profile, BuildOutcome outcome)
    {
        if (outcome == BuildOutcome.Built)
        {
            Run(profile);
            return;
        }

        if (outcome == BuildOutcome.Stopped || _builder.NotStarted is not null)
        {
            End(false, _builder.NotStarted is { } why ? $"Couldn't start dotnet. {why}" : "The build was stopped.", []);
            return;
        }

        // The build reads the content too, and stops at a file that isn't JSON. That's a mistake in the content as any other.
        // It names the file from the game's folder, which needn't be the project's.
        var problems = _output.Problems.Select(line => ContentProblem.FromBuild(line, file => _project.NameOf(Path.Combine(profile.Root, file)))).ToList();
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
            _readsScenes = SuperHas(exe, Encoding.UTF8.GetBytes(SceneMark));
            _inScenes = Task.Run(() => SceneCheck.Of(_scenes, _project));
            _startedAt = Stopwatch.GetTimestamp();
            _stopped = false;
            Start(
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

    private void Ran(GameProfile profile, int code, IReadOnlyList<ContentProblem> inScenes)
    {
        string[] printed = [.. _printed.Where(line => !string.IsNullOrWhiteSpace(line))];

        // The mistakes come together at the end, after anything the game printed itself while it loaded, and a few name no file.
        var problems = code == 0 ? [] : InScenes(ContentProblem.FromGame(printed, NameOf).SkipWhile(problem => problem.File is null)).ToList();
        string? stopped = _errors.FirstOrDefault(line => line.StartsWith("The game stopped while it was loading", StringComparison.Ordinal));
        if (stopped is not null)
        {
            problems.Add(new ContentProblem(null, null, stopped));
        }

        // A rule of the game's own that failed has left something unchecked, so it isn't left to the log.
        problems.AddRange(_errors.Where(line => line.StartsWith("The rule ", StringComparison.Ordinal)).Select(line => new ContentProblem(null, null, line)));

        if (code is not (0 or 1) || (code == 1 && problems.Count == 0))
        {
            string[] last = [.. (_errors.IsEmpty ? printed : [.. _errors]).Where(line => !string.IsNullOrWhiteSpace(line)).Take(6)];
            End(false, $"{profile.Name} stopped with exit code {code} before its content was checked.", [.. last.Select(line => new ContentProblem(null, null, line.Trim()))]);
            return;
        }

        // Not before now, as they'd hide a game that ended before it had looked at anything.
        problems.AddRange(Unsaid(inScenes, problems, _readsScenes, stopped is not null).ToList());

        string? refused = _errors.FirstOrDefault(line => line.StartsWith("The schemas couldn't be written", StringComparison.Ordinal));
        if (stopped is null && refused is null)
        {
            GameBuild.KeepSchemas(profile, _code!.Result);
        }

        // When nothing is wrong the game says so, and names what it looked at.
        var (ok, said) = _forSchemas ? Refreshed(profile, problems.Count, stopped is not null, refused)
            : problems.Count > 0 ? (false, Count(profile, problems.Count))
            : (true, printed.LastOrDefault(line => line.StartsWith("No mistakes in ", StringComparison.Ordinal))
                ?? (!_readsScenes && printed.Any(line => line.StartsWith("The game loads no data", StringComparison.Ordinal))
                    ? "The game loads no data, so only the scenes were checked. They have no mistakes."
                    : $"No mistakes in the content of {profile.Name}."));
        End(ok, said, problems, looked: true);
    }

    /// <summary>
    /// What the editor's own check of the scenes adds to what the game said, so that no mistake is there twice.
    /// <list type="bullet">
    /// <item>A game that looked at its scenes has the last word on them, as it knows their components too. It has said
    /// what the editor would, in its own words, and what it let pass is right.</item>
    /// <item>A game that stopped while it was loading may not have come to a scene. The editor says what's wrong with the
    /// files that the game named nothing in.</item>
    /// <item>A game with a Super from before there were scene files says nothing about any, so the editor says it all.</item>
    /// </list>
    /// </summary>
    private static IEnumerable<ContentProblem> Unsaid(IReadOnlyList<ContentProblem> inScenes, IReadOnlyList<ContentProblem> said, bool readsScenes, bool stopped) =>
        !readsScenes ? inScenes
        : stopped ? inScenes.Where(problem => said.All(other => other.File != problem.File))
        : [];

    /// <summary>What the game found, with the entity a mistake is about for one in a scene.</summary>
    private IEnumerable<ContentProblem> InScenes(IEnumerable<ContentProblem> found)
    {
        var scenes = _scenes.Names().Select(name => _project.NameOf(_scenes.FileOf(name))).ToHashSet(StringComparer.Ordinal);
        var read = new Dictionary<string, Scene?>(StringComparer.Ordinal);
        foreach (var problem in found)
        {
            if (problem.File is not { } file || !scenes.Contains(file))
            {
                yield return problem;
                continue;
            }

            if (!read.TryGetValue(file, out var scene))
            {
                TextFiles.Try(() => scene = SceneReader.Read(File.ReadAllBytes(_project.FileOf(file))).Scene);
                read[file] = scene;
            }

            yield return SceneCheck.About(problem, scene);
        }
    }

    /// <summary>Says which schemas are other than they were. Mistakes in the content don't keep them from being written.</summary>
    private (bool Ok, string Said) Refreshed(GameProfile profile, int problems, bool stopped, string? refused)
    {
        var now = Schemas();
        string written = string.Join(", ", now.Except(_schemasBefore).Select(schema => schema.Key).Order(StringComparer.Ordinal));
        string also = problems > 0 ? $" {Count(profile, problems)}" : "";
        return stopped ? (false, $"The schemas weren't written, as {profile.Name} stopped while it was loading.")
            : refused is not null ? (false, refused)
            : now.Count == 0 ? (false, $"{profile.Name} wrote no schemas to {RecordFolder.SchemasFolder}. It writes one for each catalog it loads.{also}")
            : (true, (written.Length > 0 ? $"Wrote {written}." : "The schemas were up to date.") + also);
    }

    private void Start(ProgramCommand command, Action<string> onLine, Action<string>? onError, string status)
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

        _step = Step.Running;
        _task = _play.Tasks.Begin(_forSchemas ? $"Writing the schemas of {_play.Profile!.Name}" : $"Checking the content of {_play.Profile!.Name}", "", Stop);
        _play.Log.Add(LogKind.Editor, status);
    }

    /// <summary>Ends the game that looks at its content, before it's done.</summary>
    private void Stop()
    {
        if (_running is { } running && !_stopped)
        {
            _stopped = true;
            Task.Run(running.Kill);
        }
    }

    /// <summary>Ends the run with an answer, which has each problem on a line of its own under what sums it up.</summary>
    /// <param name="looked">Whether the game got to look at its content.</param>
    private void End(bool ok, string said, IReadOnlyList<ContentProblem> problems, bool looked = false)
    {
        _step = Step.None;
        _builder.Release();
        if (_task is { } task)
        {
            // One that found mistakes has done what it's for.
            _play.Tasks.End(task, looked ? TaskOutcome.Done : _stopped ? TaskOutcome.Stopped : TaskOutcome.Failed);
            _task = null;
        }

        string text = string.Join('\n', problems.Select(problem => problem.ToString()).Prepend(said));
        if (ByItself && !looked)
        {
            _play.Log.AddLines(LogKind.Editor, $"{(_forSchemas ? "The schemas couldn't be refreshed" : "The content couldn't be checked again")}. {text}", problem: true);
            return;
        }

        _seen = Stamps(problems.Select(problem => problem.File).OfType<string>().Distinct().Where(file => File.Exists(_project.FileOf(file))));
        var values = Values();
        _found = [.. problems.Select(problem => (problem, values.GetValueOrDefault(problem.File ?? "")))];
        Problems = problems;
        Answer = new CommandResult(ok, text);
        _play.Log.AddLines(LogKind.Editor, Answer.Text, problem: !ok);
    }

    private Dictionary<string, FileStamp> Stamps(IEnumerable<string> files) => files.ToDictionary(file => file, file => FileStamp.Of(_project.FileOf(file)));

    /// <summary>What each file with problems holds now.</summary>
    private Dictionary<string, JsonElement?> Values() => _seen.Keys.ToDictionary(file => file, Read);

    /// <summary>What a file holds now, or null when it can't be read as JSON.</summary>
    private JsonElement? Read(string file)
    {
        try
        {
            return JsonFiles.Parse(TextFiles.Read(_project.FileOf(file)));
        }
        catch (Exception e) when (SchemaFile.Unreadable(e))
        {
            return null;
        }
    }

    /// <summary>The text of each schema by its file's name in the project.</summary>
    private Dictionary<string, string> Schemas()
    {
        var schemas = new Dictionary<string, string>();
        string folder = _project.FileOf(RecordFolder.SchemasFolder);
        TextFiles.Try(() =>
        {
            foreach (string file in Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json") : [])
            {
                schemas[_project.NameOf(file)] = File.ReadAllText(file);
            }
        });
        return schemas;
    }

    /// <summary>What the project calls a file the game names from its content folder. One the project doesn't have keeps its name.</summary>
    private string NameOf(string file)
    {
        string name = RecordFolder.ContentFolder + "/" + file;
        return File.Exists(Path.Combine(_project.Root, name)) ? name : file;
    }

    /// <summary>Whether the game is built with a Super that has the option. One that hasn't takes no notice of it and plays.</summary>
    private static bool Knows(string exe) => SuperHas(exe, Encoding.Unicode.GetBytes(Option));

    /// <summary>Whether the Super that a game is built with has this in it: a text of its code in UTF-16, or a name in it in UTF-8.</summary>
    private static bool SuperHas(string exe, byte[] text)
    {
        bool has = false;
        TextFiles.Try(() => has = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(exe)!, "Super.dll")).AsSpan().IndexOf(text) >= 0);
        return has;
    }

    private static string Count(GameProfile profile, int problems) => $"{profile.Name} has {Counted(problems)} in its content.";

    private static string Counted(int problems) => $"{problems} {(problems == 1 ? "problem" : "problems")}";

    /// <summary>Whether what a problem is about is as it was, by what its file had then and what it has now.</summary>
    private static bool Stands(ContentProblem problem, JsonElement? then, JsonElement? now)
    {
        if (now is null || then is null)
        {
            return now is null && then is null;
        }

        // An item that's wrong is known by its list, as the ones before it can come and go.
        string? About(JsonElement? values) => problem.Field is { } field ? RecordSession.At(values, field.Split('[')[0])?.GetRawText() : null;
        string? was = About(then);
        bool known = was is not null || problem.Text.EndsWith(" is missing", StringComparison.Ordinal);
        return known ? JsonValues.Same(was, About(now)) : JsonValues.Same(then.Value.GetRawText(), now.Value.GetRawText());
    }
}
