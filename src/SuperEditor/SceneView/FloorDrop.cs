using System.Numerics;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// Puts entities on the floor: straight down, or up, until one of them or something under it rests on what's below. That's
/// the top of another thing's box, as far as it's under this one, or the ground at zero where there's no such thing.
/// </summary>
public static class FloorDrop
{
    /// <summary>The least drop that's worth a change, which is less than a position is written with.</summary>
    private const float Least = 0.0005f;

    /// <summary>
    /// The command that puts what's selected on the floor, or null when nothing selected can go anywhere or it's all there
    /// already.
    /// </summary>
    public static string? Command(SceneSession session) =>
        session is { Name: { } scene, Whole: { } whole }
            ? SceneArrangement.Command(scene, whole, Of(whole, session.Placed, session.SelectedTops))
            : null;

    /// <summary>
    /// The transforms that put these entities on the floor, by their paths. None of them may be under another. The lowest
    /// goes first, so those that are over each other land on each other. An entity with no transform stays where it is.
    /// </summary>
    public static IReadOnlyDictionary<string, TransformValues> Of(WholeScene whole, IReadOnlyList<PlacedEntity> placed, IReadOnlyList<string> paths)
    {
        var moving = HandledEntity.Of(whole, placed, paths);
        var own = moving.Select(entity => entity.Path).ToHashSet(StringComparer.Ordinal);
        return Of(placed, moving, MovingOver);

        string? MovingOver(string owner)
        {
            for (string? at = owner; at is not null; at = ScenePath.ParentOf(at))
            {
                if (own.Contains(at))
                {
                    return at;
                }
            }

            return null;
        }
    }

    /// <summary>The same for entities that are known as they are now, in the order the answer is to have.</summary>
    /// <param name="movingOver">Which of them an entity is or is under, or null for none, by the entity's owner.</param>
    internal static IReadOnlyDictionary<string, TransformValues> Of(
        IReadOnlyList<PlacedEntity> placed, IReadOnlyList<HandledEntity> entities, Func<string, string?> movingOver)
    {
        var moving = entities.ToDictionary(entity => entity.Path, StringComparer.Ordinal);
        var boxes = moving.Keys.ToDictionary(path => path, _ => new List<FloorBox>(), StringComparer.Ordinal);
        var rest = new List<FloorBox>(placed.Count);
        foreach (var one in placed)
        {
            if (FloorBox.Of(one) is { } box)
            {
                (movingOver(one.Owner) is { } path ? boxes[path] : rest).Add(box);
            }
        }

        var dropped = new Dictionary<string, TransformValues>(StringComparer.Ordinal);
        foreach (var (path, own) in boxes.Select(one => (one.Key, Boxes: BoxesOr(one.Value, moving[one.Key]))).OrderBy(one => one.Boxes.Min(box => box.Bottom)))
        {
            float drop = own.Min(box => box.Bottom - Under(box, rest));
            rest.AddRange(own.Select(box => box.Lowered(drop)));
            if (MathF.Abs(drop) >= Least)
            {
                dropped.Add(path, moving[path].Moved(new Vector3(0f, -drop, 0f)));
            }
        }

        // As they were asked for, so the command lists them in the scene's order.
        return entities.Select(entity => entity.Path).Where(dropped.ContainsKey).ToDictionary(path => path, path => dropped[path], StringComparer.Ordinal);
    }

    /// <summary>
    /// The boxes, or for an entity with nothing to see the point it's at: the axes that show for that are no thing with a
    /// bottom.
    /// </summary>
    private static List<FloorBox> BoxesOr(List<FloorBox> boxes, HandledEntity entity) => boxes.Count > 0 ? boxes : [FloorBox.Point(entity.Place)];

    /// <summary>
    /// How high what's under a box is. A box that's sunk into something comes up onto it, unless that's higher than the box's
    /// middle: one in a room whose model has a roof isn't put on that. What a box is sunk into reaches lower than the box or
    /// is under all of it, as a floor is. A stool that stands under a table is neither, and doesn't lift the table.
    /// </summary>
    private static float Under(FloorBox box, List<FloorBox> others)
    {
        float? highest = null;
        foreach (var other in others)
        {
            if (other.TopUnder(box) is { } top && !(top <= highest)
                && (top <= box.Bottom || (top <= box.Middle && (other.Bottom < box.Bottom || other.Covers(box)))))
            {
                highest = top;
            }
        }

        return highest ?? 0f;
    }
}
