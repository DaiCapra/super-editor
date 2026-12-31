using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// Has the running game show an entity where it's dragged to while that goes on, whether the drag is of the open scene or of
/// the game itself. The files get nothing before the drag ends. One that's given up puts the entity back where the game had it.
/// What physics moves is held meanwhile, or it would fall between two steps and keep its speed, and starts from rest after it.
/// </summary>
/// <remarks>
/// It looks at what's tried once a tick, so it's the same for a handle in the scene view and a number in the properties. The
/// game's entities are asked for as a drag of the open scene begins, so those follow a frame or two after it.
/// </remarks>
internal sealed class LiveDrags(LiveView live, SceneSession session, LivePlaces places)
{
    /// <summary>How many steps of a drag may wait for the game's answer. One that's stuck gets no more, and then the latest.</summary>
    private const int MostWaiting = 3;

    private readonly Dictionary<string, Held> _held = new(StringComparer.Ordinal);

    /// <summary>What was made so last and still shows as tried until the game has it, which is no drag any more.</summary>
    private IReadOnlyDictionary<string, TransformChange>? _made;

    /// <summary>A value of an entity's transform as the game had it before the drag, or null when no drag changed that.</summary>
    public JsonElement? Before(string id, string name) =>
        _held.GetValueOrDefault(id) is { } held && held.Changed.Values.Any(value => value.Name == name)
            && JsonFiles.Parse(held.Text).TryGetProperty(name, out var before) ? before : null;

    /// <summary>Ends the drag of an entity whose new place is sent by someone else, and says whether the game still holds it.</summary>
    public bool End(string id)
    {
        _made = null;
        return _held.Remove(id, out var held) && held.Still;
    }

    /// <summary>Says that what shows as tried was made so, and goes on showing until the game has it.</summary>
    public void Made() => _made = live.Scene.Tried;

    /// <summary>The transform an entity had in the game before the drag that's going on, or null when none is.</summary>
    public TransformValues? Was(string id) => _held.GetValueOrDefault(id)?.Was;

    /// <summary>Whether the game's entities are needed for a drag, whether they show or not.</summary>
    public bool Follows => session.Tried is not null || _held.Count > 0;

    /// <summary>Sends the game what changed since the last tick.</summary>
    public void Update()
    {
        if (live.Scene.Tried != _made)
        {
            _made = null;
        }

        if (!live.Game.Linked)
        {
            _held.Clear();
        }

        bool ofScene = session.Tried is not null;
        if (!live.Game.Knows || (_held.Count == 0 && !ofScene && live.Scene.Tried is null))
        {
            return;
        }

        var wanted = Wanted(ofScene);
        foreach (var (id, (key, change)) in wanted)
        {
            if (!_held.TryGetValue(id, out var held))
            {
                if (Hold(id, key) is not { } begun)
                {
                    continue;
                }

                _held.Add(id, held = begun);
            }

            if (!held.Still && live.Falls(id))
            {
                live.Game.Hold(id);
                held.Still = true;
            }

            held.Changed = change.Over(held.Changed);
            Send(id, held, change.Over(held.Changed.Of(held.Was)));
        }

        foreach (var (id, held) in _held.ToArray())
        {
            if (!live.Game.World.Entities.ContainsKey(id))
            {
                _held.Remove(id);
            }
            else if (!wanted.ContainsKey(id))
            {
                LetGo(id, held);
            }
        }
    }

    /// <summary>What's dragged now, by the ids of the game's entities, each with the open scene's key when it's dragged there.</summary>
    private Dictionary<string, (string? Key, TransformChange Change)> Wanted(bool ofScene)
    {
        var wanted = new Dictionary<string, (string?, TransformChange)>(StringComparer.Ordinal);
        if (live.Showing && live.Scene.Tried is { } tried && _made is null)
        {
            foreach (var (id, change) in tried.Where(one => one.Value.Values.Count > 0))
            {
                wanted.Add(id, (null, change));
            }
        }
        else if (ofScene)
        {
            foreach (var (key, values) in session.Tried!)
            {
                if (InFile(key) is { } file && TransformChange.Between(file, values) is { Values.Count: > 0 } change)
                {
                    foreach (string id in live.Origins.IdsOf(key))
                    {
                        wanted.Add(id, (key, change));
                    }

                    foreach (var copy in live.Origins.CopiesOf(key))
                    {
                        if (change.Only(name => copy.Follows(SceneTransform.Component, name)) is { Values.Count: > 0 } followed)
                        {
                            wanted.Add(copy.Id, (key, followed));
                        }
                    }
                }
            }
        }

        return wanted;
    }

    /// <summary>Notes where an entity is before it's dragged, or gives null for one that isn't to follow, as the file has no place for it.</summary>
    private Held? Hold(string id, string? key) =>
        live.Game.World.Entities.GetValueOrDefault(id)?.TransformText is { } text
        && LinkTransform.Read(text) is { } was
        && (key is null || places.CountsAsInFile(id))
            ? new Held(key, text) { Was = was, File = key is null ? null : InFile(key) }
            : null;

    /// <summary>
    /// Puts an entity that's no longer dragged where the file has it, when that changed, and else back where it was. It's
    /// remembered until the game has said so, as a drag that begins before that would take the dragged place for its own.
    /// </summary>
    private void LetGo(string id, Held held)
    {
        if (held.Key is { } key && InFile(key) is { } file && held.File is { } before && held.Changed.Of(file) != held.Changed.Of(before))
        {
            held.Was = held.Changed.Of(file).Over(held.Was);
            held.File = file;
        }

        var last = held.Changed.Of(held.Was);
        Send(id, held, last);
        if (held.Still && held.Sent == last)
        {
            live.Game.Release(id);
            held.Still = false;
        }

        if (held.Sent == last && held.Waiting == 0 && (held.Refused || live.Game.World.Revision != held.Answered))
        {
            _held.Remove(id);
        }
    }

    private void Send(string id, Held held, TransformChange change)
    {
        if (held.Sent == change || held.Waiting >= MostWaiting)
        {
            return;
        }

        held.Sent = change;
        held.Waiting++;
        live.Game.Set(id, LiveWorld.Transform, change.Json, why =>
        {
            held.Waiting--;
            held.Refused = why is not null;
            held.Answered = live.Game.World.Revision;
        });
    }

    /// <summary>The transform the open scene's files give the entity with this key.</summary>
    private TransformValues? InFile(string key) => session.Whole?.Scene.Find(key) is { } entity ? SceneTransform.Values(entity) : null;

    /// <summary>An entity that's dragged, or that was until a moment ago.</summary>
    /// <param name="Key">The open scene's key of it when it's dragged there, or null when it's dragged in the running game.</param>
    /// <param name="Text">Its transform in the game before the drag, as the game said it.</param>
    private sealed record Held(string? Key, string Text)
    {
        /// <summary>The transform to go back to when the drag is given up.</summary>
        public TransformValues Was { get; set; }

        /// <summary>The transform the file had before the drag.</summary>
        public TransformValues? File { get; set; }

        /// <summary>Every value the drag has changed so far, also those that are back as they were.</summary>
        public TransformChange Changed { get; set; }

        public TransformChange? Sent { get; set; }

        /// <summary>Whether the game was asked to hold it still.</summary>
        public bool Still { get; set; }

        /// <summary>How many steps the game hasn't answered.</summary>
        public int Waiting { get; set; }

        public bool Refused { get; set; }

        /// <summary>The world's revision when the game last answered. What it did shows in a later one.</summary>
        public int Answered { get; set; }
    }
}
