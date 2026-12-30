using System.Numerics;
using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// Moves, turns and scales the running game's entities. One that's from the open scene's file is changed there, with a
/// command that can be undone, so where an enemy that has walked is dropped becomes where it starts. The change goes to
/// the game over the link as well: a paused game takes in no file, and a file that already had the value tells it
/// nothing. One the file has no place for is changed in the game alone, and that isn't saved.
/// </summary>
/// <remarks>
/// A place is always counted from the parent as it stands in the game. The file then has the same place beside the parent, so
/// what's dropped on a cart that has driven off starts on the cart, where that starts, and not where it was dropped in
/// the world. A game that follows a changed file takes the whole transform from it, so an enemy that was only turned would
/// be back where it starts. <see cref="Update"/> sees that happen and gives it back what wasn't changed.
/// </remarks>
/// <param name="commands">What changes the scene's file.</param>
public sealed class LiveMoves(LiveView live, SceneSession session, ICommandRunner commands)
{
    private readonly LivePlaces _places = new(live, session);
    private readonly AwaitedMoves _awaited = new(live);
    private readonly LiveDrags _drags = new(live, session, new LivePlaces(live, session));

    /// <summary>What was changed in the file from here and still stands, the last one last, for as long as nothing else was changed after it.</summary>
    private readonly List<Made> _done = [];

    /// <summary>What was taken back from here, the last one last.</summary>
    private readonly List<Made> _undone = [];

    /// <summary>What the commands' revision was after the last one from here.</summary>
    private int _ran = -1;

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

    /// <summary>
    /// Gives an entity other values of its transform, and shows them until the game has them. The answer says whether they're kept.
    /// </summary>
    /// <param name="change">What changes, counted from the entity's parent as it stands in the game.</param>
    /// <param name="instead">Whether it comes in the place of the last one, such as for each letter of a number, so that one undo takes back all of them.</param>
    public CommandResult Set(string id, TransformChange change, bool instead = false)
    {
        var values = change.Values;
        if (values.Count == 0 || values.Any(value => !IsFinite(value.Value)))
        {
            return Fail("That isn't a place.");
        }

        if (!live.Game.Linked)
        {
            return Fail("The game isn't running any more.");
        }

        if (PlaceOf(id) is not { } place)
        {
            return Fail($"{id} has no place in the game any more.");
        }

        var answer = new CommandResult(true, place.Note);
        if (place.Saved)
        {
            string key = live.Origins.KeyOf(id)!;
            answer = Save(key, CommandFor(key, place, change), change, instead, out var before);
            if (!answer.Ok)
            {
                live.Scene.StopTrying();
                return answer;
            }

            _awaited.Add(id, change, before, InFile(key), live.Falls(id));
        }
        else
        {
            Forget();
        }

        Put(id, change);
        return answer;
    }

    /// <summary>Whether an entity can be flung: physics moves it, and the game can hold it still until then.</summary>
    public bool CanFling(string id) => live.Falls(id);

    /// <summary>
    /// Puts an entity that <see cref="CanFling"/> somewhere and has it fly off from there, in metres and radians per second
    /// along the world's axes. That's only in the game: no file is changed, so there's nothing to take back.
    /// </summary>
    public void Fling(string id, TransformChange change, Vector3 velocity, Vector3 spin)
    {
        Forget();
        Put(id, change, velocity, spin);
    }

    /// <summary>Has the game put an entity somewhere, and shows it there until it has.</summary>
    private void Put(string id, TransformChange change, Vector3 velocity = default, Vector3 spin = default)
    {
        live.Scene.Try(id, change);
        bool held = _drags.End(id, change);
        Tell(id, change, held, () =>
        {
            // Something else may be held by now.
            if (live.Scene.Tried == (id, change))
            {
                live.Scene.StopTryingWhenTold();
            }
        }, velocity, spin);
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

        _awaited.Remove(id);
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

    private bool Go(string command, List<Made> from, List<Made> to)
    {
        var made = from[^1];
        var before = InFile(made.Key);
        bool ok = commands.Run(command).Ok;
        _ran = commands.Revision;
        if (!ok || InFile(made.Key) is not { } file)
        {
            Forget();
            return false;
        }

        from.RemoveAt(from.Count - 1);
        to.Add(made);
        live.Scene.StopTrying();
        var change = made.Change.Of(file);
        foreach (string id in live.Origins.IdsOf(made.Key))
        {
            _awaited.Add(id, change, before, file, live.Falls(id));
            Tell(id, change, _drags.End(id));
        }

        return true;
    }

    /// <summary>Runs the command that changes the file, and notes what an undo would take back.</summary>
    private CommandResult Save(string key, string command, TransformChange change, bool instead, out TransformValues? before)
    {
        if (commands.Revision != _ran)
        {
            Forget();
        }

        before = InFile(key);
        var last = instead && _done.Count > 0 && _done[^1].Key == key ? _done[^1] : null;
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
        var from = last?.Before ?? before;
        if (InFile(key) != from)
        {
            _done.Add(new Made(key, from, change));
            _undone.Clear();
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
        if (!held && live.Falls(id))
        {
            live.Game.Hold(id);
            held = true;
        }

        live.Game.Set(id, LiveWorld.Transform, change.Json, why =>
        {
            Refused = why;
            _awaited.Told(id);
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
    /// Keeps up with the game, once a tick and after <see cref="LiveScene.Update"/>. An entity that the game has just put
    /// where its file has it gets back what nobody changed, such as where it had walked to. What's dragged, in the open
    /// scene too, goes along in the game.
    /// </summary>
    public void Update()
    {
        _awaited.Update();
        _drags.Update();
    }

    /// <summary>The transform the open scene's files give the entity with this key.</summary>
    private TransformValues? InFile(string key) => session.Whole?.Scene.Find(key) is { } entity ? SceneTransform.Values(entity) : null;

    private CommandResult Fail(string why)
    {
        live.Scene.StopTrying();
        return new CommandResult(false, why);
    }

    private string CommandFor(string key, LivePlace place, TransformChange change)
    {
        var written = change.Written(threeScales: session.Whole?.Scene.Find(key) is { } entity && SceneTransform.HasThreeScales(entity));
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

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    /// <summary>A change to the file.</summary>
    /// <param name="Key">The open scene's key of what it's of.</param>
    /// <param name="Before">The transform the file had.</param>
    private sealed record Made(string Key, TransformValues? Before, TransformChange Change);
}
