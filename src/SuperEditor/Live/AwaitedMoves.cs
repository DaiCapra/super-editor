using System.Numerics;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// The running game's entities whose file was changed and hasn't been taken in by the game yet. A game takes in all of a
/// transform and not only what was changed, so once it has, this gives an entity back the rest of what it had. Something that
/// falls gets back all of it: it has moved on from where it was let go, and would be back up there.
/// </summary>
internal sealed class AwaitedMoves(LiveView live)
{
    private readonly Dictionary<string, Awaited> _awaited = new(StringComparer.Ordinal);

    /// <summary>Looks out for the game to take in an entity's file, unless that has the same transform as before.</summary>
    /// <param name="change">What was changed on purpose.</param>
    /// <param name="before">The transform the file had.</param>
    /// <param name="after">The transform the file has now.</param>
    /// <param name="falls">Whether physics moves it on from there. It's only looked at once <see cref="Told"/> says that it's there.</param>
    public void Add(string id, TransformChange change, TransformValues? before, TransformValues? after, bool falls = false)
    {
        _awaited.Remove(id);
        if (after is { } file && after != before && live.Scene.ValuesOf(id) is { } now)
        {
            _awaited[id] = falls ? new Awaited(file, default, null, From: int.MaxValue) : new Awaited(file, change, now);
        }
    }

    /// <summary>Notes that the game has put something that falls where it was told to, which it shows the next time it tells of anything.</summary>
    public void Told(string id)
    {
        if (_awaited.TryGetValue(id, out var awaited) && awaited.From == int.MaxValue)
        {
            _awaited[id] = awaited with { From = live.Game.World.Revision + 1 };
        }
    }

    /// <summary>Looks out for an entity's file no longer.</summary>
    public void Remove(string id) => _awaited.Remove(id);

    /// <summary>Gives the entities that the game has just put where their files have them what nobody changed.</summary>
    public void Update()
    {
        foreach (var (id, awaited) in _awaited.ToArray())
        {
            if (!live.Showing || live.Scene.ValuesOf(id) is not { } now)
            {
                _awaited.Remove(id);
            }
            else if (live.Game.World.Revision < awaited.From)
            {
                // The game may still tell of where it was before.
            }
            else if (awaited.Last is { } last && awaited.IsTakenIn(now, last))
            {
                _awaited.Remove(id);
                live.Game.Set(id, LiveWorld.Transform, awaited.Rest(last).Json, _ => { });
            }
            else
            {
                _awaited[id] = awaited with { Last = now };
            }
        }
    }

    /// <summary>An entity whose file was changed, until the game takes that in.</summary>
    /// <param name="File">The transform the file has now.</param>
    /// <param name="Change">What of it was changed on purpose.</param>
    /// <param name="Last">The transform it last had in the game, or null when it hasn't been looked at.</param>
    /// <param name="From">The world's revision that it's looked at from.</param>
    private sealed record Awaited(TransformValues File, TransformChange Change, TransformValues? Last, int From = 0)
    {
        /// <summary>What wasn't changed, as the game last had it.</summary>
        public TransformChange Rest(TransformValues last) => new(
            Change.Position is null ? last.Position : null,
            Change.Rotation is null ? last.Rotation : null,
            Change.Scale is null ? last.Scale : null);

        /// <summary>
        /// Whether something that wasn't changed is nearer to what the file has than to what it was a moment ago. What a
        /// game moves by itself goes in steps, so only a jump to the file's place does that. It may have walked on a step since.
        /// </summary>
        public bool IsTakenIn(TransformValues now, TransformValues last) =>
            (Change.Position is null && Vector3.Distance(now.Position, File.Position) < Vector3.Distance(now.Position, last.Position))
            || (Change.Scale is null && Vector3.Distance(now.Scale, File.Scale) < Vector3.Distance(now.Scale, last.Scale))
            || (Change.Rotation is null && now.Rotation != last.Rotation && Apart(now, File) < Apart(now, last));

        /// <summary>How far one is turned from the other, as a number that's 0 for the same way and 1 for the furthest.</summary>
        private static float Apart(TransformValues one, TransformValues other) =>
            1f - MathF.Abs(Quaternion.Dot(SceneTransform.Of(one).Rotation, SceneTransform.Of(other).Rotation));
    }
}
