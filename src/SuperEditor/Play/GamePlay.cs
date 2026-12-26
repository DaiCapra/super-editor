using System.Diagnostics;
using SuperEditor.Live;
using SuperEditor.Logging;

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
/// Plays the project's game beside the editor: Play builds it when its sources changed and starts it in a window of
/// its own, as usual or straight in one scene, Stop ends it, and Record has the running game save a video of itself.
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

    /// <summary>The stamp of what the last Play found the game is built from.</summary>
    private Task<string>? _stamp;

    /// <summary>The build or the game, whichever the state says runs. The two are never there at once.</summary>
    private IRunningProgram? _running;
    private Task? _kill;
    private long _videoWaitFrom;
    private bool _playAgain;

    /// <summary>The scene that was last asked for, or null when the usual start was.</summary>
    private string? _scene;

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

    /// <summary>
    /// Whether something else builds or runs the game's files now, such as a check of its content. Play waits for that,
    /// as two builds at once would write the same files.
    /// </summary>
    internal Func<bool> Taken { get; set; } = () => false;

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

    /// <summary>Whether Play does anything now. It does while the game plays too: the game is stopped and started again.</summary>
    public bool CanPlay => Profile is not null && State is PlayState.Stopped or PlayState.Playing;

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

    /// <summary>Builds the game if it needs it and starts it. A game that's playing is stopped first.</summary>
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
        switch (State)
        {
            case PlayState.Building when _running is null && _stamp is { IsCompleted: true } stamp && !Taken():
                Build(profile, stamp.Result);
                break;
            case PlayState.Building when _running is { HasExited: true } build:
                _running = null;
                Built(profile, build.ExitCode);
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
            case PlayState.Stopping when _kill is { IsCompleted: true }:
                _kill = null;
                _running = null;
                Set(PlayState.Stopped, "Stopped.");
                if (_playAgain)
                {
                    Begin(profile);
                }

                break;
        }
    }

    /// <summary>Ends the game with the editor, which is what started it.</summary>
    public void Dispose()
    {
        _recording?.End();
        _running?.Kill();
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

        _scene = scene;
        if (State == PlayState.Playing)
        {
            _playAgain = true;
            Stop();
        }
        else
        {
            Begin(profile);
        }
    }

    private void Begin(GameProfile profile)
    {
        _playAgain = false;
        _output.ClearProblems();
        Problems = [];
        Set(PlayState.Building, $"Looking for what changed in {profile.Name}…");
        _stamp = GameBuild.Look(profile);
    }

    /// <summary>Builds the game, or starts it as it is when nothing it's built from has changed since its last build.</summary>
    private void Build(GameProfile profile, string stamp)
    {
        if (GameBuild.IsCurrent(profile, stamp))
        {
            Start(profile);
        }
        else
        {
            Run(GameBuild.Command(profile), LogKind.Build, PlayState.Building, $"Building {profile.Name}…");
        }
    }

    private void Built(GameProfile profile, int code)
    {
        if (code != 0)
        {
            Fail("The build failed.", _output.Problems);
            return;
        }

        GameBuild.KeepStamp(profile, _stamp!.Result);
        Start(profile);
    }

    private void Start(GameProfile profile)
    {
        string exe = profile.Exe(GameBuild.Configuration);
        if (!File.Exists(exe))
        {
            FailSaying("The build made no game.", $"There's no {profile.FromRoot(exe)}, where {GameProfile.FileName} says the game is built.");
            return;
        }

        _output.ClearProblems();

        // Starts the game about half a second sooner. Super turns it off so that a seed always draws the same picture.
        var environment = new Dictionary<string, string?> { ["DOTNET_TieredCompilation"] = "1" };
        if (_recording is not null)
        {
            // A marker left by an editor that was closed mid-video would start a video the moment the game looks.
            _recording.End();
            environment[GameRecording.EnvironmentVariable] = _recording.Marker;
        }

        Run(new ProgramCommand(exe, [.. profile.Arguments(_scene), .. Live.Open(exe)], profile.Root, environment), LogKind.Game, PlayState.Playing,
            _scene is { } scene ? $"Playing {profile.Name} in {scene}" : $"Playing {profile.Name}");
    }

    private void Ended(GameProfile profile, int code)
    {
        _recording?.End();
        if (code == 0)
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

    /// <summary>Ends the build or the game off the window's thread, as it can take a moment to go.</summary>
    private void EndRunning()
    {
        _kill = _running is null ? Task.CompletedTask : Task.Run(_running.Kill);
        Set(PlayState.Stopping, "Stopping…");
    }

    /// <summary>Starts the build or the game, and fails when it can't be started.</summary>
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

    private void Say(string status, bool problem = false) => Set(State, status, problem);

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
