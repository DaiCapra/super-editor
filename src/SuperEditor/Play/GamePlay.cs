using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;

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
/// its own, Stop ends it, and Record has the running game save a video of itself. What the game is and how it's built
/// comes from the project's <c>launcher.json</c>. Nothing here waits: <see cref="Update"/> is called every tick and
/// moves things on when a build or the game has got somewhere.
/// </summary>
public sealed partial class GamePlay : IDisposable
{
    /// <summary>The build that's played. A debug one builds fastest and says the most when it goes wrong.</summary>
    public const string Configuration = "Debug";

    /// <summary>How many problems are kept from a build or a game that failed.</summary>
    private const int MostProblems = 50;

    /// <summary>How many of a program's last lines are kept, for saying why it failed when it named no error.</summary>
    private const int TailLines = 6;

    /// <summary>How long a game that was told to end its video gets to finish it before it's stopped anyway.</summary>
    private static readonly TimeSpan VideoLimit = TimeSpan.FromSeconds(15);

    private readonly IPrograms _programs;
    private readonly GameRecording? _recording;
    private readonly Func<DateTime> _now;
    private readonly Func<string, bool> _installed;
    private readonly ConcurrentQueue<string> _lines = new();
    private readonly List<string> _errors = [];
    private readonly Queue<string> _tail = new();

    private Task<string>? _stamp;
    private string _built = "";
    private IRunningProgram? _build;
    private IRunningProgram? _game;
    private Task? _kill;
    private long _videoWaitFrom;
    private bool _playAgain;

    /// <param name="profile">The project's game, or null when there's none to play.</param>
    /// <param name="unavailable">Why there's none, for a person to read.</param>
    /// <param name="programs">What starts the build and the game.</param>
    /// <param name="stateFolder">A folder of the editor's own, where the marker for a recording is kept.</param>
    /// <param name="now">The time, for naming a video.</param>
    /// <param name="installed">Whether a program of this name can be run from anywhere.</param>
    public GamePlay(
        GameProfile? profile,
        string? unavailable,
        IPrograms? programs = null,
        string? stateFolder = null,
        Func<DateTime>? now = null,
        Func<string, bool>? installed = null)
    {
        Profile = profile;
        Unavailable = profile is null ? unavailable ?? "Open a project to play its game." : null;
        _programs = programs ?? new SystemPrograms();
        _now = now ?? (() => DateTime.Now);
        _installed = installed ?? OnPath;
        if (profile is { RecordFolder: not null })
        {
            string folder = stateFolder ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SuperEditor");
            _recording = new GameRecording(Path.Combine(folder, GameRecording.FileName(profile.Name), "game-recording"));
        }
    }

    /// <summary>The project's game, or null when there's none to play.</summary>
    public GameProfile? Profile { get; }

    /// <summary>Why there's no game to play, or null when there is one.</summary>
    public string? Unavailable { get; }

    public PlayState State { get; private set; }

    /// <summary>What's going on, in a line for the status bar. Empty until something has been asked for.</summary>
    public string Status { get; private set; } = "";

    /// <summary>What stopped the last Play: a build's errors, or the last a game said before it failed.</summary>
    public IReadOnlyList<string> Problems { get; private set; } = [];

    /// <summary>Rises whenever anything above changes, so a view knows to look again.</summary>
    public int Revision { get; private set; }

    /// <summary>Whether Play does anything now. It does while the game plays too: the game is stopped and started again.</summary>
    public bool CanPlay => Profile is not null && State is PlayState.Stopped or PlayState.Playing;

    public bool CanStop => State is PlayState.Building or PlayState.Playing;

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
    /// The game of the project that something on the command line is in: a folder, or a file in one. A project is
    /// known by the <c>launcher.json</c> at its root.
    /// </summary>
    public static GamePlay For(string? opened, IPrograms? programs = null, string? stateFolder = null)
    {
        if (opened is null)
        {
            return new GamePlay(null, null, programs, stateFolder);
        }

        string full = Path.GetFullPath(opened);
        string folder = Directory.Exists(full) ? full : Path.GetDirectoryName(full) ?? full;
        if (GameProfile.FindRoot(folder) is not { } root)
        {
            return new GamePlay(null, $"There's no game to play: no {GameProfile.FileName} in {folder} or above it says how one is built.", programs, stateFolder);
        }

        var (profile, problem) = GameProfile.Read(root);
        return new GamePlay(profile, problem, programs, stateFolder);
    }

    /// <summary>Builds the game if it needs it and starts it. A game that's playing is stopped first.</summary>
    public void Play()
    {
        if (Profile is null || State is PlayState.Building or PlayState.Stopping)
        {
            return;
        }

        if (State == PlayState.Playing)
        {
            _playAgain = true;
            Stop();
            return;
        }

        Begin(Profile);
    }

    /// <summary>Ends the build or the game. A game that's recording gets to finish its video first.</summary>
    public void Stop()
    {
        if (State == PlayState.Building)
        {
            _stamp = null;
            Ending(_build);
        }
        else if (State == PlayState.Playing)
        {
            // Killed mid-video, the game would leave a file no player opens.
            bool wait = Recording;
            _recording?.End();
            _videoWaitFrom = wait ? Stopwatch.GetTimestamp() : 0;
            if (wait)
            {
                Set(PlayState.Stopping, "Stopping: the game is finishing its video.");
            }
            else
            {
                Ending(_game);
            }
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
            Say("Recording needs ffmpeg on the PATH. Install it with: winget install Gyan.FFmpeg");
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
            Say($"Couldn't start recording: {exception.Message}");
        }
    }

    /// <summary>Moves on from whatever has finished since the last call.</summary>
    public void Update()
    {
        Drain();
        switch (State)
        {
            case PlayState.Building when _stamp is { IsCompleted: true } stamp && Profile is { } profile:
                _stamp = null;
                Build(profile, stamp.IsCompletedSuccessfully ? stamp.Result : "");
                break;
            case PlayState.Building when _build is { HasExited: true } build && Profile is { } profile:
                _build = null;
                Built(profile, build.ExitCode);
                break;
            case PlayState.Playing when _game is { HasExited: true } game && Profile is { } profile:
                _game = null;
                Ended(profile, game.ExitCode);
                break;
            case PlayState.Playing when _recording is { EndedByGame: true, Video: { } video } && Profile is { } profile:
                _recording.End();
                Say($"The game ended the recording, as it does when its window changes size: {profile.FromRoot(video)}");
                break;
            case PlayState.Stopping:
                Stopping();
                break;
        }
    }

    /// <summary>Ends the game with the editor, which is what started it.</summary>
    public void Dispose()
    {
        _recording?.End();
        _build?.Kill();
        _game?.Kill();
    }

    private void Begin(GameProfile profile)
    {
        _playAgain = false;
        _errors.Clear();
        _tail.Clear();
        Problems = [];
        Set(PlayState.Building, $"Looking for what changed in {profile.Name}…");

        // Every source file is listed, which takes a moment in a big project, so it's done off the window's thread.
        _stamp = Task.Run(() => SourceStamp.Of(profile));
    }

    /// <summary>Builds the game, or starts it as it is when nothing it's built from has changed since its last build.</summary>
    private void Build(GameProfile profile, string stamp)
    {
        _built = stamp;
        if (stamp.Length > 0 && stamp == SourceStamp.Read(StampFile(profile)) && File.Exists(profile.Exe(Configuration)))
        {
            Start(profile);
            return;
        }

        var command = new ProgramCommand(
            "dotnet",
            // Super builds every shader for the browser as well where it can, which a game on the desktop never reads.
            ["build", profile.Project, "-c", Configuration, "-p:SuperWebShaders=false", "-nologo", "-v:q"],
            profile.Root,
            // Keeps MSBuild running between builds, so the next one starts warm.
            new Dictionary<string, string?> { ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "1" });
        if (Run(command) is { } build)
        {
            _build = build;
            Set(PlayState.Building, $"Building {profile.Name}…");
        }
    }

    private void Built(GameProfile profile, int code)
    {
        if (code != 0)
        {
            Fail("The build failed.", _errors.Count > 0 ? _errors : [.. _tail]);
            return;
        }

        if (_built.Length > 0)
        {
            try
            {
                SourceStamp.Write(StampFile(profile), _built);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Without it the next Play builds again, which is slower and no worse.
            }
        }

        Start(profile);
    }

    private void Start(GameProfile profile)
    {
        string exe = profile.Exe(Configuration);
        if (!File.Exists(exe))
        {
            Fail("The build made no game.", [$"There's no {profile.FromRoot(exe)}, where {GameProfile.FileName} says the game is built."]);
            return;
        }

        _errors.Clear();
        _tail.Clear();

        // Starts the game about half a second sooner. Super turns it off so that a seed always draws the same picture.
        var environment = new Dictionary<string, string?> { ["DOTNET_TieredCompilation"] = "1" };
        if (_recording is not null)
        {
            // A marker left by an editor that was closed mid-video would start a video the moment the game looks.
            _recording.End();
            environment[GameRecording.EnvironmentVariable] = _recording.Marker;
        }

        if (Run(new ProgramCommand(exe, profile.StartArguments, profile.Root, environment)) is { } game)
        {
            _game = game;
            Set(PlayState.Playing, $"Playing {profile.Name}");
        }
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
            Fail($"{profile.Name} stopped with exit code {code}.", _errors.Count > 0 ? _errors : [.. _tail]);
        }
    }

    /// <summary>Waits for a video to be whole, then for the game or the build to be gone.</summary>
    private void Stopping()
    {
        if (_kill is null)
        {
            bool videoOpen = _recording is { VideoOpen: true } && _game is { HasExited: false }
                && Stopwatch.GetElapsedTime(_videoWaitFrom) < VideoLimit;
            if (!videoOpen)
            {
                Ending(_game ?? _build);
            }

            return;
        }

        if (!_kill.IsCompleted)
        {
            return;
        }

        _kill = null;
        _game = null;
        _build = null;
        Set(PlayState.Stopped, "Stopped.");
        if (_playAgain && Profile is { } profile)
        {
            Begin(profile);
        }
    }

    /// <summary>Ends a program off the window's thread, as it can take a moment to go.</summary>
    private void Ending(IRunningProgram? program)
    {
        _kill = program is null ? Task.CompletedTask : Task.Run(program.Kill);
        Set(PlayState.Stopping, "Stopping…");
    }

    private IRunningProgram? Run(ProgramCommand command)
    {
        try
        {
            return _programs.Start(command, _lines.Enqueue);
        }
        catch (ProgramNotStarted exception)
        {
            Fail($"Couldn't start {Path.GetFileName(command.FileName)}.", [exception.Message]);
            return null;
        }
    }

    /// <summary>Takes in what the build or the game has written since the last look.</summary>
    private void Drain()
    {
        while (_lines.TryDequeue(out string? line))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (ErrorLine().IsMatch(line) && _errors.Count < MostProblems && Tidy(line) is var error && !_errors.Contains(error))
            {
                _errors.Add(error);
            }

            _tail.Enqueue(line.Trim());
            if (_tail.Count > TailLines)
            {
                _tail.Dequeue();
            }
        }
    }

    /// <summary>An error as a build prints it, without the project it ends with and with its file counted from the root.</summary>
    private string Tidy(string line)
    {
        string text = ProjectSuffix().Replace(line.Trim(), "");
        return Profile is { } profile && text.StartsWith(profile.Root, StringComparison.OrdinalIgnoreCase)
            ? text[profile.Root.Length..].TrimStart('\\', '/')
            : text;
    }

    private void Fail(string status, IReadOnlyList<string> problems)
    {
        Problems = [.. problems];
        Set(PlayState.Stopped, status);
    }

    private void Say(string status) => Set(State, status);

    private void Set(PlayState state, string status)
    {
        State = state;
        Status = status;
        Revision++;
    }

    /// <summary>
    /// Where the stamp of the last build's sources is kept: in the game's <c>obj</c> folder, which a project's
    /// <c>.gitignore</c> leaves out and a clean takes with it.
    /// </summary>
    private static string StampFile(GameProfile profile) =>
        Path.Combine(profile.GameFolder, "obj", $"super-editor.{Configuration}.sources");

    private static bool OnPath(string program)
    {
        string[] names = OperatingSystem.IsWindows() ? [program + ".exe", program + ".cmd", program + ".bat"] : [program];
        return (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(folder => names.Any(name => File.Exists(Path.Combine(folder, name))));
    }

    /// <summary>A compiler's or MSBuild's error: "file(line,column): error CS1002: ..." or "error MSB1009: ...".</summary>
    [GeneratedRegex(@"(^|[:\s])error(\s+[A-Za-z]+\d+)?\s*:")]
    private static partial Regex ErrorLine();

    /// <summary>The project a build names in brackets at the end of each message.</summary>
    [GeneratedRegex(@"\s*\[[^\[\]]+\.\w+proj\]\s*$")]
    private static partial Regex ProjectSuffix();
}
