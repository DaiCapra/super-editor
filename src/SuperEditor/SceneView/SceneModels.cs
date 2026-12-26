using System.Collections.Concurrent;
using Super;
using SuperEditor.Browser;
using SuperEditor.Files;
using SuperEditor.Live;
using SuperEditor.Play;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// The models that the open scene and the running game name, from the build the project's game was last started from, as Super draws what a
/// build cooked and not the file it's made from. They're read beside the interface and arrive one after the other. A
/// box stands in for one that hasn't yet, that isn't in the build, or that can't be read. The build is looked at now and
/// then, and the models it changed are read again.
/// </summary>
/// <param name="play">The game that's built, or null when there's none and only the built-in shapes show.</param>
/// <param name="live">The running game's entities, or null where no game can show.</param>
public sealed class SceneModels(SceneSession session, GamePlay? play, LiveScene? live = null)
{
    /// <summary>How many ticks pass between looks at whether the game was built again, and tries of a model that couldn't be read.</summary>
    public const int LookEvery = 120;

    /// <summary>How many bytes of models are shown in one tick once there are more, so that no frame waits long for the GPU.</summary>
    private const long WeightATick = 8 << 20;

    private readonly string? _content = play?.Profile?.ContentFolder(GameBuild.Configuration);

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<Arrival> _arrived = [];
    private Task _reading = Task.CompletedTask;

    /// <summary>The last build there was, or null before the first.</summary>
    private FileStamp? _build;
    private int _scene = -1;
    private int _game = -1;

    /// <summary>Every model a run of the game has shown so far.</summary>
    private readonly HashSet<string> _shown = new(StringComparer.Ordinal);
    private long _tick;

    /// <summary>Rises whenever a model arrives, changes or goes.</summary>
    public int Revision { get; private set; }

    /// <summary>Whether every model that can be read is there.</summary>
    public bool Rests => _reading.IsCompleted && _arrived.IsEmpty && (_build is null || _entries.Values.All(entry => entry.Build == _build));

    /// <summary>The model with this name, or null while there's none to show.</summary>
    public SceneModel? Of(string name) => _entries.GetValueOrDefault(name)?.Model;

    /// <summary>
    /// Keeps up with the scene and the game's build, and tells the session how big what arrived is. It's called once a
    /// tick.
    /// </summary>
    /// <param name="wait">
    /// Whether to have every model there at once. That's for when nobody is looking, such as for a screenshot, which
    /// then doesn't depend on how fast the disk is.
    /// </param>
    public void Update(bool wait = false)
    {
        if (_content is not null)
        {
            if (_tick++ % LookEvery == 0)
            {
                LookAtBuild(_content);
            }

            bool changed = FollowScene();
            ReadNext(_content);
            if (wait)
            {
                _reading.Wait();
            }

            if (changed | TakeArrived(wait ? long.MaxValue : WeightATick))
            {
                Revision++;
                var boxes = _entries.Where(entry => entry.Value.Model is not null).ToDictionary(entry => entry.Key, entry => entry.Value.Model!.Box, StringComparer.Ordinal);
                session.Measure(boxes);
                live?.Measure(boxes);
            }
        }

        if (Rests)
        {
            session.Measured();
        }
    }

    /// <summary>
    /// Has everything read again after another build, and what couldn't be read tried again. While a build is writing its
    /// files there may be none, and what's there is shown until there are.
    /// </summary>
    private void LookAtBuild(string content)
    {
        var stamp = FileStamp.Of(ThumbnailMaker.ManifestIn(content));
        if (stamp != FileStamp.Missing)
        {
            _build = stamp;
        }

        foreach (var entry in _entries.Values.Where(entry => entry.TryAgain))
        {
            entry.TryAgain = false;
            entry.Build = null;
        }
    }

    /// <summary>
    /// Keeps an entry for each model the scene or the game names, and says whether one that was there went. What the game
    /// had once stays until it ends, as the next shot it fires has the same model as the last.
    /// </summary>
    private bool FollowScene()
    {
        if (_scene == session.Revision && _game == (live?.Shape ?? -1))
        {
            return false;
        }

        _scene = session.Revision;
        if (live is not null)
        {
            _game = live.Shape;
            if (live.Placed.Count == 0)
            {
                _shown.Clear();
            }

            _shown.UnionWith(live.Placed.Select(placed => placed.Model).OfType<string>());
        }

        var named = session.Placed.Select(placed => placed.Model).OfType<string>().Concat(_shown).Where(name => BuiltInShape.Named(name) is null).ToHashSet(StringComparer.Ordinal);
        bool gone = false;
        foreach (string name in _entries.Keys.Where(name => !named.Contains(name)).ToArray())
        {
            gone |= _entries[name].Model is not null;
            _entries.Remove(name);
        }

        foreach (string name in named)
        {
            _entries.TryAdd(name, new Entry());
        }

        return gone;
    }

    /// <summary>Reads what isn't from the last build yet, once what was read before that has all been taken.</summary>
    private void ReadNext(string content)
    {
        if (_build is not { } build || !_reading.IsCompleted || !_arrived.IsEmpty)
        {
            return;
        }

        (string Name, SceneModel? Last)[] next = [.. _entries.Where(entry => entry.Value.Build != build).Select(entry => (entry.Key, entry.Value.Model))];
        if (next.Length > 0)
        {
            _reading = Task.Run(() =>
            {
                var files = new CookedFolder(content);
                foreach (var (name, last) in next)
                {
                    _arrived.Enqueue(Read(files, name, last, build));
                }
            });
        }
    }

    /// <summary>Reads one model, or gives the one there was when the build has the same.</summary>
    private static Arrival Read(CookedFolder files, string name, SceneModel? last, FileStamp build)
    {
        try
        {
            bool same = last is not null && files.KindOf(name) == ContentKind.Model && files.HashOf(name) == last.Hash;
            return new Arrival(name, build, same ? last : SceneModel.Read(files, name));
        }
        catch (Exception e)
        {
            // A broken model can fail in any way, and has none to show. One the system couldn't read now may only be busy,
            // though one that ends too soon is broken as well.
            return TextFiles.IsFailure(e) && e is not EndOfStreamException ? new Arrival(name, build, last, TryAgain: true) : new Arrival(name, build, null);
        }
    }

    /// <summary>Takes in what was read, up to a weight in bytes, and says whether any of it is new.</summary>
    private bool TakeArrived(long most)
    {
        bool changed = false;
        for (long weight = 0; weight < most && _arrived.TryDequeue(out var arrival);)
        {
            if (!_entries.TryGetValue(arrival.Name, out var entry))
            {
                continue;
            }

            (entry.Build, entry.TryAgain) = (arrival.Build, arrival.TryAgain);
            if (!ReferenceEquals(entry.Model, arrival.Model))
            {
                entry.Model = arrival.Model;
                weight += arrival.Model?.Weight ?? 0;
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>What came of reading a model.</summary>
    /// <param name="Build">The build it was read from.</param>
    /// <param name="Model">The model, or null when there's none to show.</param>
    /// <param name="TryAgain">Whether the system couldn't read it now.</param>
    private sealed record Arrival(string Name, FileStamp Build, SceneModel? Model, bool TryAgain = false);

    /// <summary>A model that the scene names.</summary>
    private sealed class Entry
    {
        public SceneModel? Model { get; set; }

        /// <summary>The build it was last looked for in, or null before that.</summary>
        public FileStamp? Build { get; set; }
        public bool TryAgain { get; set; }
    }
}
