using System.Numerics;
using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// Moves, turns and scales the running game's entities. One that's from the open scene's file is changed there, with a
/// command that can be undone, so where an enemy that has walked is dropped becomes where it starts. The change goes to
/// the game over the link as well, as a file that already had the value tells it nothing. One the file has no place for is
/// changed in the game alone, and that isn't saved.
/// </summary>
/// <remarks>
/// A place is always counted from the parent as it stands in the game. The file then has the same place beside the parent, so
/// what's dropped on a cart that has driven off starts on the cart, where that starts, and not where it was dropped in
/// the world.
/// </remarks>
/// <param name="commands">What changes the scene's file.</param>
public sealed class LiveMoves(LiveView live, SceneSession session, ICommandRunner commands)
{
    private readonly LivePlaces _places = new(live, session);
    private readonly LiveDrags _drags = new(live, session, new LivePlaces(live, session));
    private readonly LiveFieldDrags _fields = new(live, session);

    /// <summary>What was changed in the file from here and still stands, the last one last, for as long as nothing else was changed after it.</summary>
    private readonly List<List<MadeOne>> _done = [];

    /// <summary>What was taken back from here, the last one last.</summary>
    private readonly List<List<MadeOne>> _undone = [];

    /// <summary>What the commands' revision was after the last one from here.</summary>
    private int _ran = -1;

    /// <summary>Whether something of the open scene was dragged at the last tick.</summary>
    private bool _tried;

    /// <summary>Why the game refused the last change, or null when it took it or hasn't answered.</summary>
    public string? Refused { get; private set; }

    /// <summary>What shows of the game.</summary>
    public LiveView View => live;

    /// <summary>
    /// Whether <see cref="Undo"/> has something to take back: the last thing that was changed is one from here, and it's in
    /// the file.
    /// </summary>
    public bool CanUndo => _done.Count > 0 && IsNewest;

    /// <summary>Whether <see cref="Redo"/> has something to do again: nothing was changed since it was taken back.</summary>
    public bool CanRedo => _undone.Count > 0 && IsNewest;

    /// <summary>Whether nothing was changed after the last command from here, and that one is in the file.</summary>
    private bool IsNewest => commands.Revision == _ran && commands.IsNewest;

    /// <summary>Where a change to an entity's place goes, or null when the game has no such entity or it has no place.</summary>
    public LivePlace? PlaceOf(string id) => _places.Of(id);

    /// <summary>The same for several that are changed together. It only counts as saved when all of it is.</summary>
    public LivePlace? PlaceOf(IReadOnlyList<string> ids)
    {
        var all = ids.Select(PlaceOf).OfType<LivePlace>().ToList();
        if (all.Count < 2)
        {
            return all.FirstOrDefault();
        }

        int saved = all.Count(place => place.Saved);
        string note = saved == all.Count ? $"Moving these {all.Count} is saved in {session.Name}, as where they start."
            : saved == 0 ? $"Moving these {all.Count} isn't saved."
            : $"Moving {saved} of these {all.Count} is saved in {session.Name}, and the rest only moves in the game.";
        return all[0] with { Entity = saved == all.Count ? all[0].Entity : null, Note = note };
    }

    /// <summary>
    /// Gives an entity other values of its transform, and shows them until the game has them. The answer says whether they're kept.
    /// </summary>
    /// <param name="change">What changes, counted from the entity's parent as it stands in the game.</param>
    /// <param name="instead">Whether it comes in the place of the last one, such as for each letter of a number, so that one undo takes back all of them.</param>
    public CommandResult Set(string id, TransformChange change, bool instead = false) =>
        Set(new Dictionary<string, TransformChange> { [id] = change }, instead);

    /// <summary>
    /// The same for several entities at once, as one step for an undo. Those that no file has a place for go back with the rest then.
    /// </summary>
    public CommandResult Set(IReadOnlyDictionary<string, TransformChange> changes, bool instead = false)
    {
        if (changes.Count == 0 || changes.Values.Any(change => change.Values.Count == 0 || change.Values.Any(value => !IsFinite(value.Value))))
        {
            return Fail("That isn't a place.");
        }

        if (!live.Game.Linked)
        {
            return Fail("The game isn't running any more.");
        }

        var there = changes.Where(one => PlaceOf(one.Key) is not null).ToDictionary(StringComparer.Ordinal);
        if (there.Count == 0)
        {
            return Fail($"{changes.First().Key} has no place in the game any more.");
        }

        var answer = new CommandResult(true, PlaceOf([.. there.Keys])!.Note);
        var made = there.Select(one => new MadeOne(PlaceOf(one.Key)!.Saved ? live.Origins.KeyOf(one.Key) : null, one.Key, null, one.Value)).ToList();
        if (made.Any(one => one.Key is not null))
        {
            answer = Save(made, instead);
            if (!answer.Ok)
            {
                live.Scene.StopTrying();
                return answer;
            }
        }
        else
        {
            Forget();
        }

        Put(there);
        return answer;
    }

    /// <summary>Whether an entity can be flung: physics moves it, and the game can hold it still until then.</summary>
    public bool CanFling(string id) => live.Falls(id);

    /// <summary>
    /// Puts entities that <see cref="CanFling"/> somewhere and has them fly off from there, in metres and radians per second
    /// along the world's axes. That's only in the game: no file is changed, so there's nothing to take back.
    /// </summary>
    /// <param name="flights">Where each one is let go of, by its id, and how it flies off from there.</param>
    public void Fling(IReadOnlyDictionary<string, (TransformChange Change, Vector3 Velocity, Vector3 Spin)> flights)
    {
        Forget();
        Put(flights.ToDictionary(one => one.Key, one => one.Value.Change), flights);
    }

    /// <summary>Has the game put entities somewhere, and shows them there until it has.</summary>
    private void Put(
        IReadOnlyDictionary<string, TransformChange> changes, IReadOnlyDictionary<string, (TransformChange Change, Vector3 Velocity, Vector3 Spin)>? flights = null)
    {
        live.Scene.Try(changes);
        var shown = live.Scene.Tried;
        var held = changes.Keys.Where(_drags.End).ToHashSet(StringComparer.Ordinal);
        _drags.Made();
        int waiting = changes.Count;
        foreach (var (id, change) in changes)
        {
            var (_, velocity, spin) = flights?.GetValueOrDefault(id) ?? default;
            Tell(id, change, held.Contains(id), () =>
            {
                // Something else may be held by now.
                if (--waiting == 0 && ReferenceEquals(live.Scene.Tried, shown))
                {
                    live.Scene.StopTryingWhenTold();
                }
            }, velocity, spin);
        }
    }

    /// <summary>
    /// Takes the last change back out of the file, if it's still the last, and puts the entity where it was in the game. That's
    /// for a number that was being typed and is given up.
    /// </summary>
    /// <param name="was">The values there were in the game before it.</param>
    public CommandResult TakeBack(string id, TransformChange was)
    {
        var answer = new CommandResult(true, "");
        if (commands.Revision == _ran)
        {
            answer = commands.Instead(null);
            _ran = commands.Revision;
            if (answer.Ok && _done.Count > 0)
            {
                _done.RemoveAt(_done.Count - 1);
            }
        }

        live.Scene.StopTrying();
        Tell(id, was, _drags.End(id));
        return answer;
    }

    /// <summary>
    /// Something of the game was changed that's in no file. An undo would now take back what was changed before that, which
    /// isn't what anyone means by it, so there's nothing to take back any more.
    /// </summary>
    public void Forget()
    {
        _done.Clear();
        _undone.Clear();
    }

    /// <summary>
    /// Takes back the last thing that was moved here, in the file and in the running game, and says whether it did. The entity
    /// goes to where the file has it, as a file says where it starts and not where the game had taken it.
    /// </summary>
    public bool Undo() => CanUndo && Go("undo", _done, _undone);

    /// <summary>Does what was taken back last again.</summary>
    public bool Redo() => CanRedo && Go("redo", _undone, _done);

    /// <summary>
    /// Takes back or does again what wasn't moved here, by the editor's own command. With nothing left to do for it, what was moved
    /// here can still be done again.
    /// </summary>
    /// <param name="command">Either <c>undo</c> or <c>redo</c>.</param>
    public void Other(string command)
    {
        bool newest = IsNewest;
        if (!commands.Run(command).Ok && newest)
        {
            _ran = commands.Revision;
        }
    }

    private bool Go(string command, List<List<MadeOne>> from, List<List<MadeOne>> to)
    {
        var made = from[^1];
        bool ok = commands.Run(command).Ok;
        _ran = commands.Revision;
        if (!ok || made.Any(one => one.Key is { } key && InFile(key) is null))
        {
            Forget();
            return false;
        }

        from.RemoveAt(from.Count - 1);
        to.Add(made);
        live.Scene.StopTrying();
        foreach (var one in made)
        {
            var change = one.Key is { } key ? one.Change.Of(InFile(key)!.Value)
                : from == _done && one.Before is { } before ? one.Change.Of(before)
                : one.Change;
            foreach (string id in one.Key is null ? [one.Id] : live.Origins.IdsOf(one.Key))
            {
                if (live.Game.World.Entities.ContainsKey(id))
                {
                    Tell(id, change, _drags.End(id));
                }
            }
        }

        return true;
    }

    /// <summary>Runs the command that changes the file, and notes what an undo would take back.</summary>
    private CommandResult Save(List<MadeOne> made, bool instead)
    {
        // Several of the game's can be one of the file's, where code placed the scene more than once.
        var saved = made.Where(one => one.Key is not null).GroupBy(one => one.Key!).Select(same => same.Last()).ToList();
        string command = CommandFor(saved);
        if (commands.Revision != _ran)
        {
            Forget();
        }

        List<MadeOne> now =
        [
            .. saved.Select(one => one with { Before = InFile(one.Key!) }),
            .. made.Where(one => one.Key is null).Select(one => one with { Before = _drags.Was(one.Id) ?? InGame(one.Id) }),
        ];
        var last = instead && now.Count == 1 && _done.Count > 0 && _done[^1] is [var only] && only.Key == now[0].Key ? only : null;
        var answer = last is null ? commands.Run(command) : commands.Instead(command);
        _ran = commands.Revision;
        if (!answer.Ok)
        {
            return answer;
        }

        if (last is not null)
        {
            _done.RemoveAt(_done.Count - 1);
        }

        // A command that leaves the file as it was has no place in the history, and there's nothing to take back.
        if (last is not null)
        {
            now[0] = now[0] with { Before = last.Before };
        }

        if (now.Any(one => one.Key is { } key && InFile(key) != one.Before))
        {
            _done.Add(now);
            _undone.Clear();
        }
        else if (now.Count > saved.Count)
        {
            Forget();
        }

        return answer;
    }

    /// <summary>
    /// Has the game give an entity these values. What physics moves is held for that, as it would keep the speed it had, and
    /// then goes on with this one.
    /// </summary>
    /// <param name="held">Whether the game holds it already.</param>
    private void Tell(string id, TransformChange change, bool held, Action? answered = null, Vector3 velocity = default, Vector3 spin = default)
    {
        Refused = null;
        // The file goes first: one that came after this would put a ball that has fallen on back up.
        live.Game.Files.Send();
        if (!held && live.Falls(id))
        {
            live.Game.Hold(id);
            held = true;
        }

        live.Game.Set(id, LiveWorld.Transform, change.Json, why =>
        {
            Refused = why ?? Refused;
            answered?.Invoke();
        });
        if (held)
        {
            live.Game.Release(id, velocity, spin);
        }
    }

    /// <summary>A value of an entity's transform as the game had it before the drag that's going on, or null when none changes that.</summary>
    internal JsonElement? BeforeDrag(string id, string name) => _drags.Before(id, name);

    /// <summary>
    /// Keeps up with the game, once a tick and after <see cref="LiveScene.Update"/>. What's dragged, in the open scene too,
    /// goes along in the game.
    /// </summary>
    public void Update()
    {
        live.Drags = live.Game.Linked && (_drags.Follows || _fields.Follows);
        if (session.Tries && !_tried)
        {
            live.Origins.Refresh();
        }

        _tried = session.Tries;
        _drags.Update();
        _fields.Update();
    }

    /// <summary>The transform the open scene's files give the entity with this key.</summary>
    private TransformValues? InFile(string key) => session.Whole?.Scene.Find(key) is { } entity ? SceneTransform.Values(entity) : null;

    /// <summary>The transform an entity has in the game now.</summary>
    private TransformValues? InGame(string id) => live.Game.World.Entities.GetValueOrDefault(id)?.TransformText is { } text ? LinkTransform.Read(text) : null;

    private CommandResult Fail(string why)
    {
        live.Scene.StopTrying();
        return new CommandResult(false, why);
    }

    private string CommandFor(List<MadeOne> saved)
    {
        if (saved is not [var one])
        {
            return $"scene arrange {CommandArguments.Written(session.Name!)} {JsonValues.Object(saved.Select(each => (WholeScene.PathOf(each.Key!), JsonValues.Object(Written(each)))))}";
        }

        var place = PlaceOf(one.Id)!;
        var written = Written(one);
        if (written is [var (name, value)])
        {
            return SceneValue.Command(session.Name!, place.Entity!, $"{place.Component}.{name}", value);
        }

        string values = JsonValues.Object(written);
        if (place.Component == SceneTransform.Component)
        {
            return $"scene arrange {CommandArguments.Written(session.Name!)} {JsonValues.Object([(place.Entity!, values)])}";
        }

        // What the file changes in there already is written again with it, as a component is set as a whole.
        string all = session.Scene?.Find(place.Entity!)?.Components.TryGetValue(place.Component, out var has) == true
            ? JsonValues.Spaced(SceneComponent.Over(has, JsonFiles.Parse(values)))
            : values;
        return SceneValue.Command(session.Name!, place.Entity!, place.Component, all);
    }

    /// <summary>The values that change, as the file has each.</summary>
    private IReadOnlyList<(string Name, string Json)> Written(MadeOne one) =>
        one.Change.Written(threeScales: session.Whole?.Scene.Find(one.Key!) is { } entity && SceneTransform.HasThreeScales(entity));

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    /// <summary>What was changed of one entity. All that was changed together is one step.</summary>
    /// <param name="Key">The open scene's key of what it's of, or null for one that was only changed in the game.</param>
    /// <param name="Id">Its id in the game.</param>
    /// <param name="Before">The transform the file had, or the game for one that's only changed there.</param>
    private sealed record MadeOne(string? Key, string Id, TransformValues? Before, TransformChange Change);
}
