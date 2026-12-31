using System.Diagnostics;
using System.Numerics;
using System.Text;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Logging;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// The inside of the game that's playing, over the link Super games have with <c>--link</c>: whether it's paused, and
/// its entities while something shows them. Only <see cref="Capture()"/> waits for the game. What it says is taken in by
/// <see cref="Update"/>, and a game without a link, such as one on an older Super, just never answers.
/// </summary>
public sealed class LiveGame : IRunningGame, IDisposable
{
    public LiveGame(EditorLog? log = null) => Files = new LiveFiles(this, log);

    /// <summary>The version of the link this reads. A game says a higher one when this couldn't follow it.</summary>
    private const int Version = 1;

    /// <summary>What a game's build writes beside it when it has a link, which is never published.</summary>
    private const string DevFile = "content.dev.json";

    /// <summary>The longest path of a socket on every system, in bytes.</summary>
    private const int LongestPath = 100;

    /// <summary>The most lines taken in at once, so a busy game doesn't hold up the editor's own frame.</summary>
    private const int MostAtOnce = 20_000;

    /// <summary>How long <see cref="Capture()"/> waits. The window stands still meanwhile, and a game answers in a frame or two unless it's stuck.</summary>
    private static readonly TimeSpan CaptureLimit = TimeSpan.FromSeconds(5);

    private static int _opened;

    /// <summary>Who waits for the answers to which requests. Each is told why the game refused, or null when it did as asked.</summary>
    private readonly Dictionary<long, Action<string?>> _waiting = [];

    /// <summary>What the game has said of its world as a scene since its last answer.</summary>
    private readonly List<LeftOut> _leftOut = [];
    private string? _scene;

    private LiveLine? _line;
    private string? _path;
    private string? _broken;
    private long _sent;
    private bool _watching;
    private bool _told;

    /// <summary>Whether the game answered and is still there.</summary>
    public bool Linked { get; private set; }

    /// <summary>Whether the game stands still.</summary>
    public bool Paused { get; private set; }

    /// <summary>
    /// Whether the game can hold an entity still, as far as is known. One made with an older Super refuses the first time
    /// it's asked, and isn't asked again.
    /// </summary>
    public bool CanHold { get; private set; } = true;

    /// <summary>The same for whether it takes files, which it's also asked once.</summary>
    public bool CanTakeFiles { get; private set; } = true;

    /// <summary>What brings it the scenes that commands change.</summary>
    public LiveFiles Files { get; }

    /// <summary>Its entities, while <see cref="Watch"/> asked for them.</summary>
    public LiveWorld World { get; } = new();

    /// <summary>Whether <see cref="World"/> is the game as it is now, and not what was left from when it was last asked for.</summary>
    internal bool Knows => Linked && _watching && _told && World.Tick is not null;

    /// <summary>Rises whenever anything above but the world changes, so a view knows to look again.</summary>
    public int Revision { get; private set; }

    /// <summary>Why the game can't be paused or looked into now, or null when it can.</summary>
    /// <param name="name">What the game is called.</param>
    /// <param name="playing">Whether it's playing.</param>
    public string? Unavailable(string name, bool playing)
    {
        if (Linked)
        {
            return null;
        }

        return !playing ? "Play the game to pause it."
            : _broken ?? (_line is null
                ? $"{name} can't be paused, as only a game with content has a link."
                : $"Waiting for {name} to answer. One made with a Super from before games had a link never does.");
    }

    /// <summary>
    /// Gets ready for a game that's about to start, and returns the options that have it listen, or none for a game that
    /// has no link: it would stop at them.
    /// </summary>
    /// <param name="exe">The game's program.</param>
    public IReadOnlyList<string> Open(string exe)
    {
        Close();
        if (!HasLink(exe))
        {
            return [];
        }

        _path = NewPath();
        _line = new LiveLine(_path);
        return ["--link", _path];
    }

    /// <summary>Whether a game has a link, by its program.</summary>
    internal static bool HasLink(string exe) =>
        File.Exists(Path.Combine(Path.GetDirectoryName(exe)!, DevFile)) && Encoding.UTF8.GetByteCount(PathOf(int.MaxValue)) <= LongestPath;

    /// <summary>A place for one more game to listen at.</summary>
    internal static string NewPath()
    {
        string path = PathOf(Interlocked.Increment(ref _opened));

        // One left by another editor with this process's id, which can't be running any more.
        Forget(path);
        return path;
    }

    /// <summary>Takes away the file of a game that's gone. One that was stopped had no chance to.</summary>
    internal static void Forget(string path) => TextFiles.Try(() => File.Delete(path));

    /// <summary>
    /// Goes on with a game that was started and paused before, and has it play. A frozen one has to run again already.
    /// </summary>
    /// <param name="line">The line to it.</param>
    /// <param name="said">What it has said on that so far.</param>
    /// <param name="requests">How many requests it was sent, of which the last may not be answered yet.</param>
    internal void Take(string path, LiveLine line, IReadOnlyList<string> said, int requests)
    {
        Close();
        (_path, _line, _sent) = (path, line, requests);

        // It's asked to stand still once more: it answers in a frame, and so doesn't make up for the time it was frozen.
        _waiting[requests] = _ => Ask("pause", _ => Resume());
        foreach (string told in said)
        {
            Read(told);
        }
    }

    private static string PathOf(int number) => Path.Combine(Path.GetTempPath(), $"super-{Environment.ProcessId}-{number}");

    /// <summary>Lets go of the game, which has ended or is about to.</summary>
    public void Close()
    {
        _line?.Dispose();
        _line = null;
        _broken = null;
        _sent = 0;
        CanHold = true;
        CanTakeFiles = true;
        if (_path is { } path)
        {
            Forget(path);
            _path = null;
        }

        Lose();
    }

    public void Pause() => Ask("pause");

    /// <summary>Has a paused game go on.</summary>
    public void Resume() => Ask("resume");

    /// <summary>Plays one tick, and pauses a game that was playing.</summary>
    public void Step() => Ask("step");

    /// <summary>
    /// Changes values of an entity's component in the running game. Nothing is saved. The new values come as any change
    /// the game tells of does.
    /// </summary>
    /// <param name="entity">The entity's id.</param>
    /// <param name="fields">The fields that change, as a JSON object.</param>
    /// <param name="answered">Told why the game refused, or null when it did it, once it has answered. It isn't when the game ends first.</param>
    public void Set(string entity, string component, string fields, Action<string?> answered) => Ask($"set {entity} {component} {fields}", answered);

    /// <summary>
    /// Has physics leave an entity where it's put, until <see cref="Release"/>. The game lets go by itself when the editor
    /// is gone.
    /// </summary>
    public void Hold(string entity) => Ask($"hold {entity}", why =>
    {
        if (IsUnknown(why))
        {
            CanHold = false;
            Revision++;
        }
    });

    /// <summary>Whether the game refused as it's made with a Super that doesn't know the request.</summary>
    private static bool IsUnknown(string? refused) => refused?.StartsWith("There's no request", StringComparison.Ordinal) == true;

    public void Wrote(ProjectFolder project, IEnumerable<string> names) => Files.Wrote(project, names);

    /// <summary>Gives the game the text of scenes and prefabs that were saved. It takes in all of them or none.</summary>
    /// <param name="files">A JSON object with each file's text by its path in the content folder.</param>
    /// <param name="answered">Told why the game refused, or null when it has them.</param>
    internal void SendFiles(string files, Action<string?> answered) => Ask($"files {files}", why =>
    {
        CanTakeFiles &= !IsUnknown(why);
        answered(why);
    });

    /// <summary>Lets go of an entity that's held, with this speed in metres and radians per second along the world's axes.</summary>
    public void Release(string entity, Vector3 velocity = default, Vector3 spin = default)
    {
        if (CanHold)
        {
            Ask(velocity == default && spin == default
                ? $"release {entity}"
                : $"release {entity} {JsonValues.Object([("velocity", SceneTransform.Json(velocity)), ("spin", SceneTransform.Json(spin))])}");
        }
    }

    /// <summary>The running game's entities as they are now, as a scene file. It waits for the game's answer.</summary>
    /// <exception cref="CommandRefused">There's no game to ask, or it can't.</exception>
    public GameCapture Capture() => Captured("capture", "");

    /// <inheritdoc cref="IRunningGame.Capture(string)"/>
    public GameCapture Capture(string entity) => Captured($"capture {entity}", entity + " ");

    /// <param name="before">What comes before the scene in the answer.</param>
    private GameCapture Captured(string wanted, string before)
    {
        if (!Linked)
        {
            throw new CommandRefused(_broken ?? "There's no running game to take the entities of. Play it in the editor first.");
        }

        GameCapture? captured = null;
        string? refused = null;
        Ask(wanted, why =>
        {
            // A game that only knows to send all of its entities does that, whatever is asked for.
            refused = why ?? (_scene?.StartsWith(before, StringComparison.Ordinal) == false ? "The game is made with an older Super, which can't send one entity alone." : null);
            captured = refused is null && _scene is { } scene ? new GameCapture(scene[before.Length..], [.. _leftOut]) : null;
        });

        long request = _sent;
        long asked = Stopwatch.GetTimestamp();
        while (_waiting.ContainsKey(request) && Stopwatch.GetElapsedTime(asked) < CaptureLimit)
        {
            Update();
            Thread.Sleep(1);
        }

        return captured ?? throw new CommandRefused(refused
            ?? (Linked ? "The game doesn't answer, so there's nothing to save. Look at whether it's stuck." : "The game ended before it could answer."));
    }

    /// <summary>
    /// Starts or stops following the entities. The game copies its world for that, so it's only asked while something
    /// shows them. What was known stays until the game tells anew.
    /// </summary>
    public void Watch(bool on)
    {
        if (_watching == on)
        {
            return;
        }

        _watching = on;
        if (Linked)
        {
            AskForEntities();
        }
    }

    /// <summary>Takes in what the game said since the last call.</summary>
    public void Update()
    {
        if (_line is not { } line)
        {
            return;
        }

        for (int i = 0; i < MostAtOnce && line.TryRead(out string said); i++)
        {
            Read(said);
        }

        if (line.Gone && _broken is null)
        {
            _broken = "The game let go of the link.";
            Lose();
        }
    }

    public void Dispose() => Close();

    private void Ask(string request, Action<string?>? answered = null)
    {
        if (Linked)
        {
            _line!.Send(request);
            _sent++;
            if (answered is not null)
            {
                _waiting[_sent] = answered;
            }
        }
    }

    private void AskForEntities()
    {
        _told = false;
        if (!_watching)
        {
            Ask("unwatch entities");
            return;
        }

        Ask("watch entities", refused =>
        {
            // What came before the answer was of the last time it was asked.
            if (refused is null)
            {
                World.Clear();
                _told = true;
            }
        });
    }

    private void Read(string line)
    {
        // Nearly every line of a busy game is one of these.
        if (line.StartsWith("set ", StringComparison.Ordinal))
        {
            World.Read(line);
            return;
        }

        var words = new LinkWords(line);
        switch (words.Take())
        {
            case "super-link" when int.TryParse(words.Take(), out int version) && version > Version:
                _broken = "The game is made with a Super whose link is newer than this editor.";
                break;
            case "playing" when _broken is null:
                Stand(paused: false);
                break;
            case "paused" when _broken is null:
                Stand(paused: true);
                break;
            case "ok" when long.TryParse(words.Take(), out long done):
                Answer(done, null);
                break;
            case "refused" when long.TryParse(words.Take(), out long refused):
                Answer(refused, words.Take() ?? "The game refused.");
                break;
            case "left-out" when words.Take() is { } component && int.TryParse(words.Take(), out int entities):
                _leftOut.Add(new LeftOut(component, entities, words.Take() ?? ""));
                break;
            case "scene":
                _scene = words.Rest;
                break;
            case "spawn" or "destroy" or "unset" or "tick":
                World.Read(line);
                break;
        }
    }

    /// <summary>Takes in the answer to a request, of which 0 is the call itself. What the game told before it belongs to it.</summary>
    /// <param name="refused">Why the game refused, or null when it did as asked.</param>
    private void Answer(long request, string? refused)
    {
        if (request == 0)
        {
            _broken = refused;
        }
        else if (_waiting.Remove(request, out var answered))
        {
            answered(refused);
        }

        ForgetTold();
    }

    private void ForgetTold()
    {
        _leftOut.Clear();
        _scene = null;
    }

    private void Stand(bool paused)
    {
        bool first = !Linked;
        Linked = true;
        Paused = paused;
        Revision++;
        if (first && _watching)
        {
            AskForEntities();
        }
    }

    private void Lose()
    {
        Linked = false;
        Paused = false;
        _waiting.Clear();
        Files.Clear();
        ForgetTold();
        World.Clear();
        Revision++;
    }
}
