using System.Diagnostics;
using SuperEditor.Files;
using SuperEditor.Live;

namespace SuperEditor.Play;

/// <summary>
/// Keeps a game ready for Play: once it's built it's started out of sight, plays its first tick, which loads its scene, and
/// waits there. Play then only has to show it. It's muted, and once it has settled it's frozen, so it costs memory and
/// nothing else. While a game plays the next one is readied beside it, so Play after Stop shows that. A game reads its saves
/// and its settings as it loads, so one that was readied before those changed is given up. When something it's built from changes it's ended, and another one is started once that's built.
/// It needs a game with a link, as that's what holds it, and a place in the editor's window to play in.
/// </summary>
public sealed class GameStandby : IDisposable
{
    /// <summary>What the game is asked as soon as it listens, which is before its first tick.</summary>
    private const string Hold = "pause\nstep\n";

    /// <summary>How many requests <see cref="Hold"/> is, and what the game says once it has done them.</summary>
    private const int HoldRequests = 2;
    private const string Held = "ok 2";

    /// <summary>Where a Super game notes, beside its settings, whether its graphics driver works.</summary>
    private const string DriverMark = "gpu-backend.json";
    private const string Starting = "starting";

    /// <summary>
    /// How long a game that's to end gets to close itself. One that's killed in its first seconds takes its graphics driver
    /// for broken the next time, and starts on another.
    /// </summary>
    private static readonly TimeSpan CloseLimit = TimeSpan.FromSeconds(3);

    private readonly GamePlay _play;
    private readonly TimeSpan _quiet;
    private readonly TimeSpan _settles;
    private readonly TimeSpan _settlesOnVulkan;
    private readonly TimeSpan _playsFirst;
    private readonly string _data;
    private readonly List<string> _said = [];

    private Task? _copy;
    private Waiting? _game;
    private Task _ending = Task.CompletedTask;

    /// <summary>The change that the game was built after, and the one after which it didn't start.</summary>
    private long _change;
    private long _failed;
    private long _heldAt;
    private bool _frozen;
    private GameMute _mute = new();

    /// <summary>The change that the files the game runs from were copied after.</summary>
    private long _copied;

    /// <summary>When the game that plays was first seen to, or 0 while none does.</summary>
    private long _playsFrom;

    /// <summary>What the saves and settings were like when the game was started beside one that plays, or null when none did.</summary>
    private string? _dataBefore;

    /// <summary>Whether the game was seen to start on Vulkan because it left the choice to Super, which only notes that then.</summary>
    private bool _choseVulkan;

    /// <summary>Whether the game that waits was told to use Vulkan.</summary>
    private bool _onVulkan;

    /// <param name="quiet">How long nothing has to change before a game is started.</param>
    /// <param name="settles">How long a game that chooses its own graphics driver goes on drawing before it's frozen. It's longer than a Super game takes to trust its graphics driver, which is 5 seconds.</param>
    /// <param name="playsFirst">How long a game has played before the next is readied, so that two don't load at once.</param>
    /// <param name="data">The folder of the game's settings. Without it, it's the one a Super game with the project's name has.</param>
    public GameStandby(GamePlay play, TimeSpan? quiet = null, TimeSpan? settles = null, TimeSpan? playsFirst = null, string? data = null)
    {
        (_play, _quiet, _settles) = (play, quiet ?? TimeSpan.FromSeconds(4), settles ?? TimeSpan.FromSeconds(7));
        _playsFirst = playsFirst ?? TimeSpan.FromSeconds(0.5);
        _settlesOnVulkan = settles ?? TimeSpan.FromSeconds(1.5);
        _data = data ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), play.Profile?.Name ?? "");
    }

    /// <summary>Whether Play can go on with the game that waits, or is loading, as nothing has changed since it was built.</summary>
    public bool IsCurrent => _game is { Program.HasExited: false } && _play.Ahead.IsBuilt && _change == _play.Ahead.Change
        && (_dataBefore is null || _dataBefore == DataStamp());

    /// <summary>Moves on, and starts or ends the game when it's time.</summary>
    /// <param name="wanted">Whether a game is to be kept ready at all.</param>
    /// <param name="awake">Whether someone is at the editor. No game is started while they work elsewhere, and one that waits is kept.</param>
    public void Update(bool wanted, bool awake)
    {
        if (_play.Profile is not { } profile)
        {
            return;
        }

        if (_copy is { IsCompleted: true } copy)
        {
            _copy = null;
            _play.Turn.Leave(this);
            if (!copy.IsCompletedSuccessfully)
            {
                _failed = _change;
            }
            else
            {
                _copied = _change;
                if (wanted && _play.State == PlayState.Stopped && _change == _play.Ahead.Change)
                {
                    _dataBefore = null;
                    Start(profile);
                }
            }
        }

        bool plays = _play.State == PlayState.Playing;
        _playsFrom = !plays ? 0 : _playsFrom == 0 ? Stopwatch.GetTimestamp() : _playsFrom;
        if (_game is not null && _dataBefore is not null && _play.State == PlayState.Stopped)
        {
            // Nothing writes there any more, so one look is enough.
            if (!IsCurrent)
            {
                End();
            }

            _dataBefore = null;
        }

        if (_game is not null)
        {
            Follow(wanted);
            return;
        }

        long change = _play.Ahead.Change;
        if (!wanted || !awake || _copy is not null || !_ending.IsCompleted || !_play.Ahead.IsBuilt || change == _failed
            || Stopwatch.GetElapsedTime(change) < _quiet || !LiveGame.HasLink(profile.Exe(GameBuild.Configuration)))
        {
            return;
        }

        if (plays)
        {
            // It runs from the same files as the one that plays, which can't be written now, so they have to be right already.
            if (!_play.Replacing && change == _copied && Stopwatch.GetElapsedTime(_playsFrom) >= _playsFirst && CanStartBeside())
            {
                (_change, _dataBefore) = (change, DataStamp());
                Start(profile);
            }
        }
        else if (_play.State == PlayState.Stopped && _play.Turn.Take(this))
        {
            _change = change;
            _copy = Task.Run(() => RunCopy.Update(profile));
        }
    }

    /// <summary>Told that the files the game runs from were copied, of a build that was begun after this change.</summary>
    internal void Copied(long change) => _copied = change;

    /// <summary>Whether another game can start while one plays: it's known where its settings are, and it won't take the driver for broken.</summary>
    private bool CanStartBeside() => Directory.Exists(_data) && Mark() is ("" or Starting);

    /// <summary>
    /// What a Super game that leaves the graphics driver to the engine has noted of it: nothing once it has drawn for five
    /// seconds, and until then that it's starting. One that starts meanwhile would take that for a crash and use another
    /// driver, unless it's told which to use. Then it notes nothing either, so it needn't draw for as long.
    /// </summary>
    private string Mark()
    {
        string file = Path.Combine(_data, DriverMark);
        string mark = "";
        TextFiles.Try(() => mark = File.Exists(file) ? File.ReadAllText(file) : "");
        if (mark.Contains("\"Starting\"", StringComparison.Ordinal))
        {
            _choseVulkan = true;
            return Starting;
        }

        return mark;
    }

    /// <summary>What tells the saves and the settings of the game now from what they were or will be.</summary>
    private string DataStamp()
    {
        string stamp = "";
        TextFiles.Try(() => stamp = SourceStamp.Of(_data, [_data, _play.Profile!.SavesFolder(GameBuild.Configuration)], [], [], file => file.Name != DriverMark));

        // One that couldn't be taken is like no other.
        return stamp.Length > 0 ? stamp : Guid.NewGuid().ToString();
    }

    /// <summary>
    /// Hands over the game that waits, which plays on as soon as it's done with what it was asked, and its line to
    /// <paramref name="live"/>. Its window is for the caller to move.
    /// </summary>
    /// <param name="onLine">Gets what it has printed and will.</param>
    internal IRunningProgram Take(LiveGame live, Action<string> onLine)
    {
        var game = _game!;
        _game = null;
        if (_frozen)
        {
            game.Program.Freeze(false);
        }

        _play.Mute = _mute;
        _mute = new GameMute();
        _dataBefore = null;
        game.Printed.SendTo(onLine);
        live.Take(game.Path, game.Line, _said, HoldRequests);
        return game.Program;
    }

    /// <summary>Ends the game that waits, and says when it's gone. Until then its files can't be written.</summary>
    internal Task End()
    {
        if (_game is { } game)
        {
            bool frozen = _frozen;
            _game = null;
            _ending = Task.Run(() =>
            {
                if (frozen)
                {
                    game.Program.Freeze(false);
                }

                Close(game, CloseLimit);
            });
        }

        return _ending;
    }

    public void Dispose()
    {
        if (_game is { } game)
        {
            _game = null;

            // One that has settled can go at once.
            Close(game, _frozen ? TimeSpan.Zero : TimeSpan.FromSeconds(1.5));
        }
    }

    private void Start(GameProfile profile)
    {
        nint window = _play.WaitingWindow();
        if (window == 0)
        {
            _failed = _change;
            return;
        }

        // A game that left a mark and is gone didn't close as it should, so the next is to find that and decide for itself.
        string mark = Mark();
        _onVulkan = _choseVulkan && (mark.Length == 0 || (mark == Starting && _play.State == PlayState.Playing));
        string[] driver = _onVulkan ? ["--gpu", "vulkan"] : [];
        string path = LiveGame.NewPath();
        var printed = new HeldLines();
        try
        {
            var program = _play.Programs.Start(_play.Command(profile, [.. driver, "--link", path], window) with { EndsWithEditor = true }, printed.Add);
            _game = new Waiting(program, new LiveLine(path, Hold), path, printed);
            (_heldAt, _frozen) = (0, false);
            _said.Clear();
        }
        catch (ProgramNotStarted)
        {
            // Play says why.
            _failed = _change;
        }
    }

    private void Follow(bool wanted)
    {
        var (program, line, _, _) = _game!;
        if (program.HasExited)
        {
            // Play starts it again and shows what it says.
            _failed = _change;
            End();
            return;
        }

        if (!wanted || _change != _play.Ahead.Change)
        {
            End();
            return;
        }

        if (_frozen)
        {
            return;
        }

        _mute.Update(program, muted: true);
        while (line.TryRead(out string said))
        {
            _said.Add(said);
            if (said == Held)
            {
                _heldAt = Stopwatch.GetTimestamp();
            }
        }

        if (!_choseVulkan)
        {
            Mark();
        }

        if (_heldAt != 0 && Stopwatch.GetElapsedTime(_heldAt) >= (_onVulkan ? _settlesOnVulkan : _settles))
        {
            _frozen = true;
            program.Freeze(true);
        }
    }

    private void Close(Waiting game, TimeSpan limit)
    {
        long from = Stopwatch.GetTimestamp();
        while (!game.Program.HasExited && Stopwatch.GetElapsedTime(from) < limit)
        {
            // Asked again and again, as one that's still loading may have no window yet.
            if (!_play.CloseWaiting())
            {
                break;
            }

            Thread.Sleep(20);
        }

        game.Program.Kill();
        game.Line.Dispose();
        LiveGame.Forget(game.Path);
    }

    private sealed record Waiting(IRunningProgram Program, LiveLine Line, string Path, HeldLines Printed);

    /// <summary>What a program prints, kept until someone wants it.</summary>
    private sealed class HeldLines
    {
        private readonly Queue<string> _lines = new();
        private readonly Lock _sending = new();
        private Action<string>? _to;

        public void Add(string line)
        {
            lock (_sending)
            {
                if (_to is { } to)
                {
                    to(line);
                }
                else
                {
                    _lines.Enqueue(line);
                }
            }
        }

        public void SendTo(Action<string> to)
        {
            lock (_sending)
            {
                while (_lines.TryDequeue(out string? line))
                {
                    to(line);
                }

                _to = to;
            }
        }
    }
}
