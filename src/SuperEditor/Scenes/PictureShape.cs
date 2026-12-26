using System.Numerics;
using Super;

namespace SuperEditor.Scenes;

/// <summary>
/// The shape a box has in a camera's picture, and whether a rectangle of the picture touches it. A shape is the corners
/// of an outline with no dents, in order round it.
/// </summary>
internal static class PictureShape
{
    /// <summary>
    /// How near the camera an edge of a box is cut off. It's just past where <see cref="Camera.Pixel"/> stops giving a
    /// point a place in the picture.
    /// </summary>
    private const float NearestShown = 0.11f;

    /// <summary>
    /// The shape of the unit cube moved by <paramref name="box"/>, written into <paramref name="points"/>. It's empty
    /// for a box that's all behind the camera. One the camera stands in or beside has the part in front of the camera.
    /// A camera sees <paramref name="screen"/> of the picture.
    /// </summary>
    public static List<Vector2> OfBox(in Matrix4x4 box, in Camera camera, Vector2 screen, List<Vector2> points)
    {
        points.Clear();
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        Span<Vector3> corners = stackalloc Vector3[8];
        Span<float> depths = stackalloc float[8];
        for (int i = 0; i < 8; i++)
        {
            corners[i] = Vector3.Transform(ScenePlacement.Corners[i], box);
            depths[i] = Vector3.Dot(corners[i] - camera.Position, forward) - NearestShown;
            if (depths[i] >= 0f)
            {
                Add(corners[i], camera, screen, points);
            }
        }

        // Each edge of the box joins two corners that differ along one axis. One that goes behind the camera shows up
        // to where it does.
        for (int i = 0; i < 8; i++)
        {
            for (int axis = 1; axis < 8; axis <<= 1)
            {
                int j = i | axis;
                if (j != i && depths[i] >= 0f != depths[j] >= 0f)
                {
                    Add(Vector3.Lerp(corners[i], corners[j], depths[i] / (depths[i] - depths[j])), camera, screen, points);
                }
            }
        }

        return Hull(points);

        static void Add(Vector3 point, in Camera camera, Vector2 screen, List<Vector2> points)
        {
            if (camera.Pixel(point, screen) is { } pixel)
            {
                points.Add(pixel);
            }
        }
    }

    /// <summary>
    /// The shape of a square that's this wide in the picture round a point of the world, written into
    /// <paramref name="points"/>. It's empty when the point is behind the camera.
    /// </summary>
    public static List<Vector2> OfSquare(Vector3 middle, float width, in Camera camera, Vector2 screen, List<Vector2> points)
    {
        points.Clear();
        if (camera.Pixel(middle, screen) is { } at)
        {
            float half = width / 2f;
            points.AddRange([at + new Vector2(-half, -half), at + new Vector2(half, -half), at + new Vector2(half, half), at + new Vector2(-half, half)]);
        }

        return points;
    }

    /// <summary>
    /// Whether a shape and a rectangle have any of the picture in common. Two outlines with no dents have none exactly
    /// when some line along a side of either has them on different sides of it.
    /// </summary>
    public static bool Touches(List<Vector2> shape, Vector2 min, Vector2 max)
    {
        if (shape.Count == 0 || Apart(shape, Vector2.UnitX, min, max) || Apart(shape, Vector2.UnitY, min, max))
        {
            return false;
        }

        for (int i = 0; i < shape.Count; i++)
        {
            var side = shape[(i + 1) % shape.Count] - shape[i];
            if (Apart(shape, new Vector2(-side.Y, side.X), min, max))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether a shape and a rectangle lie apart when both are measured along a direction.</summary>
    private static bool Apart(List<Vector2> shape, Vector2 along, Vector2 min, Vector2 max)
    {
        float middle = Vector2.Dot((min + max) / 2f, along);
        float reach = Vector2.Dot((max - min) / 2f, Vector2.Abs(along));
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        foreach (var point in shape)
        {
            float at = Vector2.Dot(point, along);
            low = MathF.Min(low, at);
            high = MathF.Max(high, at);
        }

        return low > middle + reach || high < middle - reach;
    }

    /// <summary>The corners of the smallest outline with no dents that holds all of these points, in order round it, in place.</summary>
    private static List<Vector2> Hull(List<Vector2> points)
    {
        if (points.Count < 3)
        {
            return points;
        }

        points.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        Span<Vector2> hull = stackalloc Vector2[points.Count * 2];
        int count = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            int start = count;
            for (int n = 0; n < points.Count; n++)
            {
                var point = points[pass == 0 ? n : points.Count - 1 - n];
                while (count - start >= 2 && Cross(hull[count - 1] - hull[count - 2], point - hull[count - 1]) <= 0f)
                {
                    count--;
                }

                hull[count++] = point;
            }

            // The last of each half is the first of the other.
            count--;
        }

        points.Clear();
        points.AddRange(hull[..count]);
        return points;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
}
