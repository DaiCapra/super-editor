using System.Numerics;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>Where a change to the place of one of the running game's entities goes.</summary>
/// <param name="Entity">The open scene's entity whose place in the file changes, or null when no file does.</param>
/// <param name="Component">What that entity's file has for the place, such as <c>transform</c>, or <c>flame/transform</c> for one inside the scene it places.</param>
/// <param name="Note">Where it goes, said for whoever is about to move it.</param>
public sealed record LivePlace(string? Entity, string Component, string Note)
{
    /// <summary>Whether it's kept once the game ends.</summary>
    public bool Saved => Entity is not null;
}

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
    /// <summary>What was changed in the file from here and still stands, the last one last, for as long as nothing else was changed after it.</summary>
    private readonly List<Made> _done = [];

    /// <summary>What was taken back from here, the last one last.</summary>
    private readonly List<Made> _undone = [];

    /// <summary>What the commands' revision was after the last one from here.</summary>
    private int _ran = -1;

    /// <summary>The entities whose file was changed and hasn't been taken in by the game yet, by id.</summary>
    private readonly Dictionary<string, Awaited> _awaited = new(StringComparer.Ordinal);

    /// <summary>Why the game refused the last change, or null when it took it or hasn't answered.</summary>
    public string? Refused { get; private set; }

    /// <summary>What shows of the game.</summary>
    public LiveView View => live;

    /// <summary>
    /// Whether <see cref="Undo"/> has something to take back: the last thing that was changed is one from here, and it's in
    /// the file.
    /// </summary>
    public bool CanUndo => _done.Count > 0 && commands.Revision == _ran && commands.IsNewest;

    /// <summary>Whether <see cref="Redo"/> has something to do again: nothing was changed since it was taken back.</summary>
    public bool CanRedo => _undone.Count > 0 && commands.Revision == _ran && commands.IsNewest;

    /// <summary>Where a change to an entity's place goes, or null when the game has no such entity or it has no place.</summary>
    public LivePlace? PlaceOf(string id)
    {
        if (live.Game.World.Entities.GetValueOrDefault(id) is not { } entity || !entity.Components.ContainsKey(LiveWorld.Transform))
        {
            return null;
        }

        if (entity.Path is not { } path || entity.Scene is not { } scene)
        {
            return Unsaved("The game made it, so moving it isn't saved.");
        }

        if (scene != session.Name)
        {
            return Unsaved($"It's from {scene}, which isn't the open scene, so moving it isn't saved.");
        }

        if (live.Origins.KeyOf(id) is not { } key)
        {
            return Unsaved($"{scene} has no {path} any more, so moving it isn't saved.");
        }

        if (!IsWhereTheFileHasIt(entity))
        {
            return Unsaved("The game has put it under another entity than the file has it under, so moving it isn't saved.");
        }

        if (IsPlacedByCode(entity))
        {
            return Unsaved($"The game's code may have placed this {scene}, and the file doesn't say where, so moving it isn't saved.");
        }

        string owner = WholeScene.OwnerOf(key);
        string copies = live.Origins.IdsOf(key).Count > 1 ? $", and changes every {scene} in the game" : "";
        return WholeScene.PathInside(key) is { } inside
            ? new LivePlace(owner, $"{inside}{ScenePath.Separator}{SceneTransform.Component}", $"Moving it is saved in {scene}, for what {owner} places alone{copies}.")
            : new LivePlace(owner, SceneTransform.Component, $"Moving it is saved in {scene}, as where it starts{copies}.");
    }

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

            Await(id, key, change, before);
        }
        else
        {
            Forget();
        }

        live.Scene.Try(id, change);
        Tell(id, change, () =>
        {
            // Something else may be held by now.
            if (live.Scene.Tried == (id, change))
            {
                live.Scene.StopTryingWhenTold();
            }
        });
        return answer;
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
        Tell(id, was);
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
            Await(id, made.Key, change, before);
            Tell(id, change);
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

    /// <summary>Looks out for the game to take in the file, which it does with all of a transform and not only what was changed.</summary>
    private void Await(string id, string key, TransformChange change, TransformValues? before)
    {
        _awaited.Remove(id);
        if (InFile(key) is { } after && after != before && live.Scene.ValuesOf(id) is { } now)
        {
            _awaited[id] = new Awaited(after, change, now);
        }
    }

    private void Tell(string id, TransformChange change, Action? answered = null)
    {
        Refused = null;
        live.Game.Set(id, LiveWorld.Transform, change.Json, why =>
        {
            Refused = why;
            answered?.Invoke();
        });
    }

    /// <summary>
    /// Keeps up with the game, once a tick and after <see cref="LiveScene.Update"/>. An entity that the game has just put
    /// where its file has it gets back what nobody changed, such as where it had walked to.
    /// </summary>
    public void Update()
    {
        foreach (var (id, awaited) in _awaited.ToArray())
        {
            if (!live.Showing || live.Scene.ValuesOf(id) is not { } now)
            {
                _awaited.Remove(id);
            }
            else if (awaited.IsTakenIn(now))
            {
                _awaited.Remove(id);
                live.Game.Set(id, LiveWorld.Transform, awaited.Rest.Json, _ => { });
            }
            else
            {
                _awaited[id] = awaited with { Last = now };
            }
        }
    }

    /// <summary>The transform the open scene's files give the entity with this key.</summary>
    private TransformValues? InFile(string key) => session.Whole?.Scene.Find(key) is { } entity ? SceneTransform.Values(entity) : null;

    private CommandResult Fail(string why)
    {
        live.Scene.StopTrying();
        return new CommandResult(false, why);
    }

    private static LivePlace Unsaved(string note) => new(null, SceneTransform.Component, note);

    /// <summary>
    /// Whether an entity has the parent in the game that its file gives it. The file's numbers count from that one, so
    /// those from under another, such as the hand that picked a sword up, would mean nothing there.
    /// </summary>
    private bool IsWhereTheFileHasIt(LiveEntity entity)
    {
        var above = entity.Parent is { } parent ? live.Game.World.Entities.GetValueOrDefault(parent) : null;
        return ScenePath.ParentOf(entity.Path!) is { } path ? above?.Scene == entity.Scene && above?.Path == path : entity.Parent is null;
    }

    /// <summary>
    /// Whether an entity at the top of its scene may stand where code put it. The game doesn't say which scenes it opened
    /// and which its code placed, such as a torch, and there the file's place counts from the one the code gave. A scene
    /// that's there several times was placed, and so, most likely, was one with a single entity at its top beside others.
    /// </summary>
    private bool IsPlacedByCode(LiveEntity entity) =>
        ScenePath.ParentOf(entity.Path!) is null
        && (live.Origins.IdsOf(entity.Path!).Count > 1
            || (session.Whole!.Scene.Entities.Count == 1 && live.Game.World.Entities.Values.Any(other => other.Scene is { } scene && scene != entity.Scene)));

    private string CommandFor(string key, LivePlace place, TransformChange change)
    {
        var written = change.Written(threeScales: session.Whole?.Scene.Find(key) is { } entity && SceneTransform.HasThreeScales(entity));
        if (written is [var (name, value)])
        {
            return SceneValue.Command(session.Name!, place.Entity!, $"{place.Component}.{name}", value);
        }

        if (place.Component == SceneTransform.Component)
        {
            return $"scene arrange {CommandArguments.Written(session.Name!)} {JsonValues.Object([(place.Entity!, JsonValues.Object(written))])}";
        }

        // What the file changes in there already is written again with it, as a component is set as a whole.
        string all = session.Scene?.Find(place.Entity!)?.Components.TryGetValue(place.Component, out var has) == true
            ? JsonValues.Spaced(SceneComponent.Over(has, JsonFiles.Parse(JsonValues.Object(written))))
            : JsonValues.Object(written);
        return SceneValue.Command(session.Name!, place.Entity!, place.Component, all);
    }

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    /// <summary>A change to the file.</summary>
    /// <param name="Key">The open scene's key of what it's of.</param>
    /// <param name="Before">The transform the file had.</param>
    private sealed record Made(string Key, TransformValues? Before, TransformChange Change);

    /// <summary>An entity whose file was changed, until the game takes that in.</summary>
    /// <param name="File">The transform the file has now.</param>
    /// <param name="Change">What of it was changed on purpose.</param>
    /// <param name="Last">The transform it last had in the game.</param>
    private sealed record Awaited(TransformValues File, TransformChange Change, TransformValues Last)
    {
        /// <summary>What wasn't changed, as the game last had it.</summary>
        public TransformChange Rest => new(
            Change.Position is null ? Last.Position : null,
            Change.Rotation is null ? Last.Rotation : null,
            Change.Scale is null ? Last.Scale : null);

        /// <summary>
        /// Whether something that wasn't changed is nearer to what the file has than to what it was a moment ago. What a
        /// game moves by itself goes in steps, so only a jump to the file's place does that. It may have walked on a step since.
        /// </summary>
        public bool IsTakenIn(TransformValues now) =>
            (Change.Position is null && Vector3.Distance(now.Position, File.Position) < Vector3.Distance(now.Position, Last.Position))
            || (Change.Scale is null && Vector3.Distance(now.Scale, File.Scale) < Vector3.Distance(now.Scale, Last.Scale))
            || (Change.Rotation is null && now.Rotation != Last.Rotation && Apart(now, File) < Apart(now, Last));

        /// <summary>How far one is turned from the other, as a number that's 0 for the same way and 1 for the furthest.</summary>
        private static float Apart(TransformValues one, TransformValues other) =>
            1f - MathF.Abs(Quaternion.Dot(SceneTransform.Of(one).Rotation, SceneTransform.Of(other).Rotation));
    }
}
