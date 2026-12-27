using System.Collections.Concurrent;
using System.Diagnostics;
using SuperEditor.Files;
using SuperEditor.Logging;
using SuperEditor.Tasks;

namespace SuperEditor.Play;

/// <summary>What became of a build.</summary>
public enum BuildOutcome
{
    /// <summary>The game is as its sources are, whether that took a build or not.</summary>
    Built,
    Failed,
    Stopped,

    /// <summary>There's something to build that whoever asked didn't want built now.</summary>
    Left,
}

/// <summary>
/// Whose turn it is with the game's build. Play, the check of the content and building ahead all build into one folder,
/// and the last two run or copy what's there, so one waits for another.
/// </summary>
internal sealed class BuildTurn
{
    private object? _holder;

    public bool Take(object who)
    {
        _holder ??= who;
        return _holder == who;
    }

    public void Leave(object who)
    {
        if (_holder == who)
        {
            _holder = null;
        }
    }
}

/// <summary>
/// Brings the game's build up to date: waits for its turn, looks for what changed and builds no more than that. When the
/// quick build of only what changed fails, everything is built, as that also gets right what the quick one leaves alone.
/// Nothing here waits: <see cref="Update"/> moves it on.
/// </summary>
internal sealed class GameBuilder(GamePlay play, ProgramOutput output)
{
    /// <summary>What a quick build has printed, which is only worth showing if there's no other after it.</summary>
    private readonly ConcurrentQueue<string> _held = new();

    private Action<string> _say = _ => { };
    private Func<BuildPlan, bool>? _wants;
    private bool _triesAll;
    private bool _going;
    private Task<(BuildPlan Plan, SourceSnapshot? Sources)>? _look;
    private BuildPlan? _plan;
    private SourceSnapshot? _sources;
    private int _step;
    private bool _holds;
    private IRunningProgram? _running;
    private Task? _kill;
    private BackgroundTask? _task;
    private long _began;

    /// <summary>Whether it was asked for a build and hasn't said yet what became of it.</summary>
    public bool Going => _going;

    /// <summary>Why the build couldn't even be started, or null when it could.</summary>
    public string? NotStarted { get; private set; }

    /// <summary>How long the last build took, or nothing when there was nothing to build.</summary>
    public TimeSpan Took { get; private set; }

    /// <param name="say">Told what's being done, in a line for the log.</param>
    /// <param name="triesAll">Whether everything is built when the quick build fails.</param>
    /// <param name="wants">Whether a build is wanted now. Without it, any is.</param>
    public void Begin(Action<string>? say = null, bool triesAll = true, Func<BuildPlan, bool>? wants = null)
    {
        (_say, _triesAll, _wants) = (say ?? (_ => { }), triesAll, wants);
        (_going, _look, _plan, _kill, NotStarted, Took) = (true, null, null, null, null, TimeSpan.Zero);
    }

    /// <summary>
    /// Moves on, and says once what became of the build. The turn is still held after one that's <see cref="BuildOutcome.Built"/>,
    /// for whoever asked to use it, until they <see cref="Release"/> it.
    /// </summary>
    public BuildOutcome? Update()
    {
        if (!_going)
        {
            return null;
        }

        if (_kill is not null)
        {
            return _kill.IsCompleted ? End(BuildOutcome.Stopped) : null;
        }

        if (_plan is null)
        {
            // It looks only once it's its turn, as the one before may have built the same.
            if (_look is null && play.Turn.Take(this))
            {
                _look = GameBuild.Look(play.Profile!);
            }

            return _look is { IsCompleted: true } ? Plan() : null;
        }

        return _running is { HasExited: true } ended ? Next(ended.ExitCode) : null;
    }

    /// <summary>Has it stop, which <see cref="Update"/> says once it has.</summary>
    public void Stop()
    {
        if (_going && _kill is null)
        {
            _kill = _running is { } running ? Task.Run(running.Kill) : Task.CompletedTask;
        }
    }

    /// <summary>Lets the next one build.</summary>
    public void Release() => play.Turn.Leave(this);

    /// <summary>Ends a build that runs, with the editor.</summary>
    public void Kill() => _running?.Kill();

    private BuildOutcome? Plan()
    {
        (_plan, _sources) = _look!.Result;
        if (_plan.Size == BuildSize.None)
        {
            return End(BuildOutcome.Built);
        }

        if (_wants?.Invoke(_plan) == false)
        {
            return End(BuildOutcome.Left);
        }

        _began = Stopwatch.GetTimestamp();
        return Run(_plan);
    }

    private BuildOutcome? Run(BuildPlan plan)
    {
        string name = play.Profile!.Name;
        (_plan, _step) = (plan, 0);
        string title = plan.Size == BuildSize.Content ? $"Cooking the content of {name}" : $"Building {name}";
        _say($"{title}…");
        _task = play.Tasks.Begin(title, plan.Size == BuildSize.Everything ? $"Everything, as {plan.Why}" : plan.Size == BuildSize.Changed ? "Only what changed" : "", Stop);
        return Start();
    }

    private BuildOutcome? Start()
    {
        var command = _plan!.Steps[_step];
        _held.Clear();
        _holds = _triesAll && _plan.Size == BuildSize.Changed;
        Action<string> keep = _holds ? _held.Enqueue : line => output.Add(LogKind.Build, line);
        try
        {
            if (command.Writes is var (file, text))
            {
                TextFiles.Write(file, text);
            }

            _running = play.Programs.Start(command, keep);
            return null;
        }
        catch (Exception exception) when (exception is ProgramNotStarted || TextFiles.IsFailure(exception))
        {
            NotStarted = exception.Message;
            return End(BuildOutcome.Failed);
        }
    }

    private BuildOutcome? Next(int code)
    {
        _running = null;
        if (code != 0 && _holds)
        {
            play.Tasks.End(_task!, TaskOutcome.Failed);
            _say("Building only what changed failed, so everything is built.");
            return Run(BuildPlan.Everything(play.Profile!, "building only what changed failed"));
        }

        while (_held.TryDequeue(out string? line))
        {
            output.Add(LogKind.Build, line);
        }

        // Whoever asked may tell why it failed from what was printed.
        output.Drain();
        if (code != 0)
        {
            return End(BuildOutcome.Failed);
        }

        if (++_step < _plan!.Steps.Count)
        {
            return Start();
        }

        if (_sources is { } sources)
        {
            GameBuild.KeepSources(play.Profile!, sources);
        }

        return End(BuildOutcome.Built);
    }

    private BuildOutcome End(BuildOutcome outcome)
    {
        _going = false;
        _running = null;
        if (_task is { } task)
        {
            Took = Stopwatch.GetElapsedTime(_began);
            play.Tasks.End(task, outcome switch { BuildOutcome.Built => TaskOutcome.Done, BuildOutcome.Stopped => TaskOutcome.Stopped, _ => TaskOutcome.Failed });
            _task = null;
        }

        if (outcome != BuildOutcome.Built)
        {
            Release();
        }

        return outcome;
    }
}
