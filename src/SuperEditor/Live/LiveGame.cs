using System.Text;
using SuperEditor.Files;

namespace SuperEditor.Live;

/// <summary>
/// The inside of the game that's playing, over the link Super games have with <c>--link</c>: whether it's paused, and
/// its entities while something shows them. Nothing here waits for the game. What it says is taken in by
/// <see cref="Update"/>, and a game without a link, such as one on an older Super, just never answers.
/// </summary>
public sealed class LiveGame : IDisposable
{
    /// <summary>The version of the link this reads. A game says a higher one when this couldn't follow it.</summary>
    private const int Version = 1;

    /// <summary>What a game's build writes beside it when it has a link, which is never published.</summary>
    private const string DevFile = "content.dev.json";

    /// <summary>The longest path of a socket on every system, in bytes.</summary>
    private const int LongestPath = 100;

    /// <summary>The most lines taken in at once, so a busy game doesn't hold up the editor's own frame.</summary>
    private const int MostAtOnce = 20_000;

    private static int _opened;

    private LiveLine? _line;
    private string? _path;
    private string? _broken;
    private long _sent;

    /// <summary>The number of the request after whose answer the game tells of every entity, or 0 for none.</summary>
    private long _afresh;
    private bool _watching;

    /// <summary>Whether the game answered and is still there.</summary>
    public bool Linked { get; private set; }

    /// <summary>Whether the game stands still.</summary>
    public bool Paused { get; private set; }

    /// <summary>Its entities, while <see cref="Watch"/> asked for them.</summary>
    public LiveWorld World { get; } = new();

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
        string path = Path.Combine(Path.GetTempPath(), $"super-{Environment.ProcessId}-{Interlocked.Increment(ref _opened)}");
        if (!File.Exists(Path.Combine(Path.GetDirectoryName(exe)!, DevFile)) || Encoding.UTF8.GetByteCount(path) > LongestPath)
        {
            return [];
        }

        // One left by another editor with this process's id, which can't be running any more.
        TextFiles.Try(() => File.Delete(path));
        _path = path;
        _line = new LiveLine(path);
        return ["--link", path];
    }

    /// <summary>Lets go of the game, which has ended or is about to.</summary>
    public void Close()
    {
        _line?.Dispose();
        _line = null;
        _broken = null;
        _sent = _afresh = 0;
        if (_path is { } path)
        {
            // A game that was stopped had no chance to.
            TextFiles.Try(() => File.Delete(path));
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

    private void Ask(string request)
    {
        if (Linked)
        {
            _line!.Send(request);
            _sent++;
        }
    }

    private void AskForEntities()
    {
        Ask(_watching ? "watch entities" : "unwatch entities");
        _afresh = _watching ? _sent : 0;
    }

    private void Read(string line)
    {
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
            case "ok" when long.TryParse(words.Take(), out long answered) && answered == _afresh:
                // What came before this was of the last time it was asked.
                World.Clear();
                break;
            case "refused" when words.Take() == "0":
                _broken = words.Take();
                break;
            case "spawn" or "destroy" or "set" or "unset" or "tick":
                World.Read(new LinkWords(line));
                break;
        }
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
        World.Clear();
        Revision++;
    }
}
