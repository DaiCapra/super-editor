using System.Numerics;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// The box round a thing in the world as what's dropped rests on it: which part of the ground it's over, how low it reaches
/// and how high it is under something else. It can be turned any way.
/// </summary>
/// <param name="Corners">Its corners, numbered as those of the unit cube: bit by bit, whether x, y and z are at their far end.</param>
public sealed record FloorBox(Vector3[] Corners)
{
    /// <summary>
    /// How much further in than its edge a thing is over something. Two boxes that stand side by side touch there, and
    /// neither is on the other.
    /// </summary>
    private const float Hair = 0.002f;

    /// <summary>The corners of each side of a box, in the order they go round it.</summary>
    private static readonly int[][] Sides = [[0, 1, 3, 2], [4, 5, 7, 6], [0, 1, 5, 4], [2, 3, 7, 6], [0, 2, 6, 4], [1, 3, 7, 5]];

    private readonly Vector3 _min = Corners.Aggregate(Vector3.Min);
    private readonly Vector3 _max = Corners.Aggregate(Vector3.Max);

    /// <summary>How low it reaches.</summary>
    public float Bottom => _min.Y;

    /// <summary>How high its middle is.</summary>
    public float Middle => (_min.Y + _max.Y) / 2f;

    /// <summary>The box of what shows for a placed entity, or null when that's nothing or only its axes.</summary>
    public static FloorBox? Of(PlacedEntity placed)
    {
        if (placed.Look is not (PlacedLook.Model or PlacedLook.Missing))
        {
            return null;
        }

        // Not the box a click goes by, which gives something flat a thickness it doesn't have.
        var (min, max) = placed is { Look: PlacedLook.Model, Size: { } size } ? (size.Min, size.Max) : (new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 1f, 0.5f));
        return new FloorBox([.. ScenePlacement.Corners.Select(corner => Vector3.Transform(min + (max - min) * (corner + new Vector3(0.5f)), placed.World))]);
    }

    /// <summary>A box with no size at a point.</summary>
    public static FloorBox Point(Vector3 at) => new([.. Enumerable.Repeat(at, 8)]);

    /// <summary>Whether it goes at least as far to every side as another one does.</summary>
    public bool Covers(FloorBox other) => _min.X <= other._min.X && _min.Z <= other._min.Z && _max.X >= other._max.X && _max.Z >= other._max.Z;

    /// <summary>The same box this much lower.</summary>
    public FloorBox Lowered(float by) => new([.. Corners.Select(corner => corner with { Y = corner.Y - by })]);

    /// <summary>How high this box is anywhere under or over another one, or null when they're beside each other.</summary>
    public float? TopUnder(FloorBox other)
    {
        if (other._min.X > _max.X || other._max.X < _min.X || other._min.Z > _max.Z || other._max.Z < _min.Z)
        {
            return null;
        }

        var ground = other.Ground();
        float? top = null;
        foreach (int[] side in Sides)
        {
            foreach (var point in Within([.. side.Select(corner => Corners[corner])], ground))
            {
                top = MathF.Max(top ?? point.Y, point.Y);
            }
        }

        return top;
    }

    /// <summary>The corners of the outline of what it's over, going round one way. A point has one corner.</summary>
    private List<Vector2> Ground()
    {
        // Corners over each other come out a rounding error apart, and a line between those would point anywhere.
        var points = new List<Vector2>();
        foreach (var corner in Corners.Select(Flat))
        {
            if (!points.Exists(point => Vector2.Distance(point, corner) < Hair / 2f))
            {
                points.Add(corner);
            }
        }

        // Each next corner is the one that all others are on the same side of the line to.
        var start = points.MinBy(point => (point.X, point.Y));
        var outline = new List<Vector2>();
        var at = start;
        do
        {
            outline.Add(at);
            var next = at;
            foreach (var point in points)
            {
                float side = Cross(next - at, point - at);
                if (next == at || side < 0f || (side == 0f && Vector2.DistanceSquared(at, point) > Vector2.DistanceSquared(at, next)))
                {
                    next = point;
                }
            }

            at = next;
        }
        while (at != start && outline.Count < points.Count);

        return outline;
    }

    /// <summary>The part of a flat side that's over an outline, as its corners. There are none when no part of it is.</summary>
    private static List<Vector3> Within(List<Vector3> side, List<Vector2> outline)
    {
        if (outline.Count < 3)
        {
            return Over(side, outline);
        }

        // Cut along one edge of the outline after another, which leaves what's inside all of them.
        for (int i = 0; i < outline.Count && side.Count > 0; i++)
        {
            var from = outline[i];
            var along = Vector2.Normalize(outline[(i + 1) % outline.Count] - from);
            float inside = MathF.Min(Hair, outline.Max(corner => Cross(along, corner - from)) / 4f);
            var left = new List<Vector3>(side.Count + 1);
            for (int j = 0; j < side.Count; j++)
            {
                var (one, next) = (side[j], side[(j + 1) % side.Count]);
                float here = Cross(along, Flat(one) - from) - inside;
                float there = Cross(along, Flat(next) - from) - inside;
                if (here >= 0f)
                {
                    left.Add(one);
                }

                if (here >= 0f != there >= 0f)
                {
                    left.Add(Vector3.Lerp(one, next, here / (here - there)));
                }
            }

            side = left;
        }

        return side;
    }

    /// <summary>The place of a flat side straight over or under an outline that's a point or a line, at that one's middle.</summary>
    private static List<Vector3> Over(List<Vector3> side, List<Vector2> outline)
    {
        var at = outline.Aggregate(Vector2.Add) / outline.Count;
        foreach (var (second, third) in new[] { (side[1], side[2]), (side[2], side[3]) })
        {
            var first = side[0];
            var (a, b, to) = (Flat(second - first), Flat(third - first), at - Flat(first));
            float whole = Cross(a, b);
            float onSecond = Cross(to, b) / whole;
            float onThird = Cross(a, to) / whole;
            if (whole != 0f && onSecond >= 0f && onThird >= 0f && onSecond + onThird <= 1f)
            {
                return [first + (second - first) * onSecond + (third - first) * onThird];
            }
        }

        return [];
    }

    private static Vector2 Flat(Vector3 point) => new(point.X, point.Z);

    private static float Cross(Vector2 one, Vector2 other) => one.X * other.Y - one.Y * other.X;
}
