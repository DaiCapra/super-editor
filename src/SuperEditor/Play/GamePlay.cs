using System.Diagnostics;
using System.Globalization;
using SuperEditor.Live;
using SuperEditor.Logging;
using SuperEditor.Tasks;

namespace SuperEditor.Play;

/// <summary>Where a project's game is between Play and Stop.</summary>
public enum PlayState
{
    Stopped,

    /// <summary>Looking for what changed, or building it.</summary>
    Building,
    Playing,

    /// <summary>Told to end, and not gone yet.</summary>
    Stopping,
}

/// <summary>
/// Plays the project's game beside the editor: Play builds it when its sources changed and starts it, in the
/// editor's Game tab or in a window of its own, as usual or straight in one scene, Stop ends it, and Record has the running game save a video of itself.
/// The game runs from a copy of its build, so Play in a game that plays builds first and ends that game only for a new one that works.
/// What the game is, how it's built and how it's started come from the project's <c>launcher.json</c>. Nothing here
/// waits: <see cref="Update"/> is called every tick and moves things on when a build or the game has got somewhere.
/// </summary>
public sealed class GamePlay : IDisposable
{
    /// <summary>How long a game that was told to end its video gets to finish it before it's stopped anyway.</summary>
    private static readonly TimeSpan VideoLimit = TimeSpan.FromSeconds(15);

    private readonly GameRecording? _recording;
    private readonly Func<DateTime> _now;
    private readonly Func<string, bool> _installed;
    private readonly ProgramOutput _output;

    private readonly GameBuilder _builder;

    /// <summary>The copy of the build being made, and then the program in it.</summary>
    private Task? _copy;

    private IRunningProgram? _running;
    private Task? _kill;
    private long _videoWaitFrom;
    private bool _playAgain;

    /// <summary>The scene that was last asked for, or null when the usual start was.</summary>
    private string? _scene;

    /// <summary>The scene of the game that plays while another is built to take its place.</summary>
    private string? _sceneBefore;

    /// <summary>When Play was pressed, and when the game was started and how much of that was building, until its window shows.</summary>
    private long _pressedAt;
    private (long At, TimeSpan Built)? _started;
    private long _lookedForWindow;

    /// <param name="profile">The project's game, or null when there's none to play.</param>
    /// <param name="unavailable">Why there's none, for a person to read.</param>
    /// <param name="programs">What starts the build and the game.</param>
    /// <param name="stateFolder">A folder of the editor's own, where the marker for a recording is kept.</param>
    /// <param name="now">The time, for naming a video.</param>
    /// <param name="installed">Whether a program of this name can be run from anywhere.</param>
    /// <param name="log">Where what the build and the game print is written. Without one, it's a log of the game's own.</param>
    public GamePlay(
        GameProfile? profile,
        string? unavailable,
        IPrograms? programs = null,
        string? stateFolder = null,
        Func<DateTime>? now = null,
        Func<string, bool>? installed = null,
        EditorLog? log = null)
    {
        Profile = profile;
        Log = log ?? new EditorLog();
        _output = new ProgramOutput(Log, profile?.Root);
        Unavailable = profile is null ? unavailable ?? "Open a project to play its game." : null;
        Programs = programs ?? new SystemPrograms();
        _builder = new GameBuilder(this, _output);
        Ahead = new BuildAhead(this);
        _now = now ?? (() => DateTime.Now);
        _installed = installed ?? SystemPrograms.OnPath;
        if (profile is { RecordFolder: not null })
        {
            string folder = stateFolder ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SuperEditor");
            _recording = new GameRecording(Path.Combine(folder, GameRecording.FileName(profile.Name), "game-recording"));
        }
    }

    /// <summary>The project's game, or null when there's none to play.</summary>
    public GameProfile? Profile { get; }

    /// <summary>Where every line the build and the game print is written, and each <see cref="Status"/> between them.</summary>
    public EditorLog Log { get; }

    /// <summary>The inside of the game while it plays: whether it's paused, and its entities.</summary>
    public LiveGame Live { get; } = new();

    /// <summary>What starts the build and the game.</summary>
    internal IPrograms Programs { get; }

    /// <summary>What the editor does in the background, builds of the game among it.</summary>
    public BackgroundTasks Tasks { get; } = new();

    /// <summary>What builds the game before anyone presses Play.</summary>
    public BuildAhead Ahead { get; }

    /// <summary>Whose turn it is to build the game, or to use what was built.</summary>
    internal BuildTurn Turn { get; } = new();

    /// <summary>Whether the game plays while another is built to take its place.</summary>
    internal bool Replacing { get; private set; }

    /// <summary>Whether the game's window shows in the editor's. One of its own is looked for without this.</summary>
    internal Func<bool> WindowShows { get; set; } = () => false;

    /// <summary>
    /// Asked as the game starts for the window it opens inside, as <c>--parent-window</c> gives it, or zero for a
    /// window of its own.
    /// </summary>
    internal Func<nint> Window { get; set; } = () => 0;

    /// <summary>Why there's no game to play, or null when there is one.</summary>
    public string? Unavailable { get; }

    public PlayState State { get; private set; }

    /// <summary>
    /// What's going on, in a line. Empty until something has been asked for. The status bar shows it from the log.
    /// </summary>
    public string Status { get; private set; } = "";

    /// <summary>What stopped the last Play: a build's errors, or the last a game said before it failed.</summary>
    public IReadOnlyList<string> Problems { get; private set; } = [];

    /// <summary>Rises whenever anything above changes, so a view knows to look again.</summary>
    public int Revision { get; private set; }

    /// <summary>Whether Play does anything now. It does while the game plays too: once it's built again, the game is stopped and the new one started.</summary>
    public bool CanPlay => Profile is not null && (State == PlayState.Stopped || (State == PlayState.Playing && !Replacing));

    public bool CanStop => State is PlayState.Building or PlayState.Playing;

    /// <summary>The scene the game was started in, or null when it was started as usual or doesn't play.</summary>
    public string? Scene => State is PlayState.Building or PlayState.Playing ? _scene : null;

    /// <summary>Whether the game is recording a video of itself.</summary>
    public bool Recording => _recording?.Video is not null;

    /// <summary>Why Record does nothing now, or null when it would start or end a video.</summary>
    public string? CantRecord => Profile switch
    {
        null => Unavailable,
        { RecordFolder: null } game => $"{game.Name} records no videos: its {GameProfile.FileName} has no \"gameRecordFolder\".",
        _ when State != PlayState.Playing => "Play the game to record it.",
        _ => null,
    };

    /// <summary>
    /// Why the game can't be started in a scene, or null when <see cref="PlayScene"/> does it whenever
    /// <see cref="CanPlay"/> says there's something to play.
    /// </summary>
    /// <param name="scene">The scene's name, or null when none is open.</param>
    public string? CantPlayScene(string? scene) => Profile switch
    {
        null => Unavailable,
        { SceneArguments: null } game => $"{game.Name} doesn't say how it's started in one scene. Add {GameProfile.SceneExample} to its {GameProfile.FileName}, have the game open the scene it's given there, and start the editor again.",
        _ when scene is null => "Open a scene to run it.",
        _ => null,
    };

    /// <summary>
    /// The game of the project that something on the command line is in: a folder, or a file in one. A project is
    /// known by the <c>launcher.json</c> at its root.
    /// </summary>
    public static GamePlay For(string? opened, IPrograms? programs = null, string? stateFolder = null, EditorLog? log = null)
    {
        var (profile, problem) = opened is null ? (null, null) : Find(Path.GetFullPath(opened));
        return new GamePlay(profile, problem, programs, stateFolder, log: log);
    }

    /// <summary>
    /// Builds what changed and starts the game. One that's playing goes on until that's done, and for good when it
    /// can't be built.
    /// </summary>
    public void Play() => PlayIn(null);

    /// <summary>
    /// Does what <see cref="Play"/> does and has the game open a scene, such as <c>props/torch</c>. The next Play starts
    /// it as usual again.
    /// </summary>
    public void PlayScene(string scene)
    {
        if (CantPlayScene(scene) is null)
        {
            PlayIn(scene);
        }
    }

    /// <summary>Ends the build or the game. A game that's recording gets to finish its video first.</summary>
    public void Stop()
    {
        if (Replacing)
        {
            Replacing = false;
            _builder.Stop();
        }

        if (_recording is { Video: not null })
        {
            // Killed mid-video, the game would leave a file no player opens. A paused one would never finish it.
            Live.Resume();
            _recording.End();
            _videoWaitFrom = Stopwatch.GetTimestamp();
            Set(PlayState.Stopping, "Stopping: the game is finishing its video.");
        }
        else if (CanStop)
        {
            _recording?.End();
            EndRunning();
        }
    }

    /// <summary>Starts a video of the running game, or ends the one it's recording.</summary>
    public void ToggleRecording()
    {
        if (Profile is not { RecordFolder: { } folder } profile || _recording is null || State != PlayState.Playing)
        {
            return;
        }

        if (_recording.Video is { } video)
        {
            _recording.End();
            Say($"Recorded {profile.FromRoot(video)}");
            return;
        }

        if (!_installed("ffmpeg"))
        {
            Say("Recording needs ffmpeg on the PATH. Install it with: winget install Gyan.FFmpeg", problem: true);
            return;
        }

        try
        {
            string next = GameRecording.VideoFile(folder, _now(), File.Exists);
            _recording.Start(next);
            Say($"Recording {profile.FromRoot(next)}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Say($"Couldn't start recording: {exception.Message}", problem: true);
        }
    }

    /// <summary>Moves on from whatever has finished since the last call.</summary>
    public void Update()
    {
        if (Profile is not { } profile)
        {
            return;
        }

        _output.Drain();
        Live.Update();
        var built = _builder.Update();
        LookForWindow(profile);
        switch (State)
        {
            case PlayState.Building when built is { } outcome:
                Built(profile, outcome);
                break;
            case PlayState.Building when _copy is { IsCompleted: true } copy:
                _copy = null;
                _builder.Release();
                Copied(profile, copy);
                break;
            // Before a look at whether the game has ended, as what became of the build is only said once.
            case PlayState.Playing when Replacing && built is { } outcome:
                Replace(outcome);
                break;
            case PlayState.Playing when _running is { HasExited: true } game:
                _running = null;
                Ended(profile, game.ExitCode);
                break;
            case PlayState.Playing when _recording is { EndedByGame: true, Video: { } video }:
                _recording.End();
                Say($"The game ended the recording, as it does when its window changes size: {profile.FromRoot(video)}");
                break;
            case PlayState.Stopping when _kill is null && !FinishingVideo:
                EndRunning();
                break;
            case PlayState.Stopping when _kill is { IsCompleted: true } && !_builder.Going:
                _kill = null;
                _copy = null;
                _running = null;
                if (!_playAgain)
                {
                    _builder.Release();
                }

                Set(PlayState.Stopped, "Stopped.");
                if (_playAgain)
                {
                    _playAgain = false;
                    Copy(profile);
                }

                break;
        }
    }

    /// <summary>Ends the game with the editor, which is what started it.</summary>
    public void Dispose()
    {
        _recording?.End();
        _running?.Kill();
        _builder.Kill();
        Ahead.Dispose();
        Live.Dispose();
    }

    /// <summary>The game of the project that a folder or a file is in, or why there's none.</summary>
    private static (GameProfile? Profile, string? Problem) Find(string opened)
    {
        string folder = Directory.Exists(opened) ? opened : Path.GetDirectoryName(opened) ?? opened;
        return GameProfile.FindRoot(folder) is { } root
            ? GameProfile.Read(root)
            : (null, $"There's no game to play: no {GameProfile.FileName} in {folder} or above it says how one is built.");
    }

    /// <param name="scene">The scene to open, or null to start the game as usual.</param>
    private void PlayIn(string? scene)
    {
        if (Profile is not { } profile || !CanPlay)
        {
            return;
        }

        _sceneBefore = _scene;
        _scene = scene;
        _pressedAt = Stopwatch.GetTimestamp();
        _output.ClearProblems();
        Problems = [];
        Replacing = State == PlayState.Playing;
        Set(Replacing ? PlayState.Playing : PlayState.Building, $"Looking for what changed in {profile.Name}…");
        _builder.Begin(Say);
    }

    private void Built(GameProfile profile, BuildOutcome outcome)
    {
        switch (outcome)
        {
            case BuildOutcome.Built:
                Copy(profile);
                break;
            case BuildOutcome.Failed when _builder.NotStarted is { } why:
                FailSaying("Couldn't start dotnet.", why);
                break;
            case BuildOutcome.Failed:
                Fail("The build failed.", _output.Problems);
                break;
            default:
                Set(PlayState.Stopped, "Stopped.");
                break;
        }
    }

    /// <summary>Goes on once the game that's to take the place of the one that plays is built, or lets that one play on when it isn't.</summary>
    private void Replace(BuildOutcome outcome)
    {
        Replacing = false;
        if (outcome == BuildOutcome.Built)
        {
            Stop();
            _playAgain = true;
            return;
        }

        _scene = _sceneBefore;
        bool failed = outcome == BuildOutcome.Failed;
        Problems = !failed ? [] : _builder.NotStarted is { } why ? [why] : _output.Problems;
        _output.ClearProblems();
        Say($"{(failed ? "The build failed" : "The build was stopped")}. {Profile!.Name} plays on as it was.", failed);
    }

    /// <summary>Copies the build to where the game runs from, off the window's thread, as the first copy takes a moment.</summary>
    private void Copy(GameProfile profile)
    {
        string exe = profile.Exe(GameBuild.Configuration);
        if (!File.Exists(exe))
        {
            _builder.Release();
            FailSaying("The build made no game.", $"There's no {profile.FromRoot(exe)}, where {GameProfile.FileName} says the game is built.");
            return;
        }

        if (State != PlayState.Building)
        {
            Set(PlayState.Building, $"Starting {profile.Name}…");
        }

        _copy = Task.Run(() => RunCopy.Update(Path.GetDirectoryName(exe)!, Path.GetDirectoryName(profile.PlayedExe)!));
    }

    private void Copied(GameProfile profile, Task copy)
    {
        if (copy.Exception?.InnerException is { } problem)
        {
            FailSaying($"{profile.Name} couldn't be started. Close it if it still runs from before.", problem.Message);
            return;
        }

        Start(profile);
    }

    private void Start(GameProfile profile)
    {
        string exe = profile.PlayedExe;
        _output.ClearProblems();

        // Starts the game about half a second sooner. Super turns it off so that a seed always draws the same picture.
        var environment = new Dictionary<string, string?>
        {
            ["DOTNET_TieredCompilation"] = "1",
            // Its saves stay where they were before it ran from a copy, which the launcher's games share.
            [profile.SavesVariable] = profile.SavesFolder(GameBuild.Configuration),
        };
        if (_recording is not null)
        {
            // A marker left by an editor that was closed mid-video would start a video the moment the game looks.
            _recording.End();
            environment[GameRecording.EnvironmentVariable] = _recording.Marker;
        }

        string[] inside = Window() is var window and not 0 ? ["--parent-window", window.ToString(CultureInfo.InvariantCulture)] : [];
        Run(new ProgramCommand(exe, [.. profile.Arguments(_scene), .. Live.Open(exe), .. inside], profile.Root, environment), LogKind.Game, PlayState.Playing,
            _scene is { } scene ? $"Playing {profile.Name} in {scene}" : $"Playing {profile.Name}");
        _started = State == PlayState.Playing ? (Stopwatch.GetTimestamp(), _builder.Took) : null;
    }

    /// <summary>Says once in the log how long it took from Play to the game's window. Looking for that isn't free, so it's done now and then, and given up after a minute.</summary>
    private void LookForWindow(GameProfile profile)
    {
        if (_started is not var (at, built) || Stopwatch.GetElapsedTime(_lookedForWindow) < TimeSpan.FromMilliseconds(50))
        {
            return;
        }

        _lookedForWindow = Stopwatch.GetTimestamp();
        var starting = Stopwatch.GetElapsedTime(at);
        if (State != PlayState.Playing || _running is not { HasExited: false } game || starting > TimeSpan.FromMinutes(1))
        {
            _started = null;
        }
        else if (WindowShows() || game.HasWindow)
        {
            _started = null;
            // Not one of the editor's own lines, which would take the place of what it says it's doing.
            Log.Add(LogKind.Build, FormattableString.Invariant(
                $"{profile.Name}'s window showed {Stopwatch.GetElapsedTime(_pressedAt).TotalSeconds:0.0} s after Play: {built.TotalSeconds:0.0} s building and {starting.TotalSeconds:0.0} s starting."));
        }
    }

    private void Ended(GameProfile profile, int code)
    {
        _recording?.End();
        if (Replacing)
        {
            // The new one starts as soon as it's built, with nothing left to stop first.
            Replacing = false;
            Set(PlayState.Building, $"{profile.Name} ended. It starts again once it's built.");
        }
        else if (code == 0)
        {
            Set(PlayState.Stopped, $"{profile.Name} was closed.");
        }
        else
        {
            Fail($"{profile.Name} stopped with exit code {code}.", _output.Problems);
        }
    }

    /// <summary>Whether a game that was told to end its video is still writing it, and has time left to.</summary>
    private bool FinishingVideo => _recording is { VideoOpen: true } && _running is { HasExited: false }
        && Stopwatch.GetElapsedTime(_videoWaitFrom) < VideoLimit;

    /// <summary>Ends the build or the game off the window's thread, as it can take a moment to go. A copy that's being made is let finish.</summary>
    private void EndRunning()
    {
        _builder.Stop();
        _kill = _running is { } running ? Task.Run(running.Kill) : _copy?.ContinueWith(_ => { }) ?? Task.CompletedTask;
        Set(PlayState.Stopping, "Stopping…");
    }

    /// <summary>Starts the game, and fails when it can't be started.</summary>
    /// <param name="kind">What the lines the program prints are in the log.</param>
    /// <param name="state">The state while it runs.</param>
    /// <param name="status">What's said once it has started.</param>
    private void Run(ProgramCommand command, LogKind kind, PlayState state, string status)
    {
        try
        {
            _running = Programs.Start(command, line => _output.Add(kind, line));
        }
        catch (ProgramNotStarted exception)
        {
            FailSaying($"Couldn't start {Path.GetFileName(command.FileName)}.", exception.Message);
            return;
        }

        Set(state, status);
    }

    private void Fail(string status, IReadOnlyList<string> problems)
    {
        Problems = problems;
        Set(PlayState.Stopped, status, problem: true);
    }

    /// <summary>
    /// Fails for a reason no program printed, so the log doesn't have it yet. It goes in before the status that sums it
    /// up, so the status stays the newest line.
    /// </summary>
    private void FailSaying(string status, string problem)
    {
        Log.Add(LogKind.Editor, problem, problem: true);
        Fail(status, [problem]);
    }

    private void Say(string status) => Say(status, false);

    private void Say(string status, bool problem) => Set(State, status, problem);

    /// <param name="problem">Whether the status says something went wrong, which the log marks.</param>
    private void Set(PlayState state, string status, bool problem = false)
    {
        if (state is PlayState.Stopped or PlayState.Building)
        {
            Live.Close();
        }

        State = state;
        Status = status;
        Log.Add(LogKind.Editor, status, problem);
        Revision++;
    }
}
