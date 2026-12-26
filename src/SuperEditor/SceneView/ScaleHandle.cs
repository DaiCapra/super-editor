using System.Numerics;
using Super;

namespace SuperEditor.SceneView;

/// <summary>
/// The shape of the scale handle, with no state: a box at the end of a line along each of an entity's own axes, which its
/// scale is counted along, and one in the middle for all three at once. Which of them a point on the screen is on, and how
/// many times bigger a drag makes the entity.
/// </summary>
public static class ScaleHandle
{
    /// <summary>The part in the middle, which is for all three axes.</summary>
    public const int All = 3;

    /// <summary>How far from the middle a point still counts as on the box there, in interface units.</summary>
    public const float MiddleReach = 9f;

    /// <summary>How wide a box at the end of a line and the one in the middle are, in interface units.</summary>
    private const float BoxSize = 11f;
    private const float MiddleSize = 14f;

    /// <summary>How many lines a box is filled with, which is enough for them to run together.</summary>
    private const int BoxLines = 9;

    private static readonly Color MiddleColor = Color.Hex("#B9BCC4");

    /// <summary>
    /// The line for an axis from end to end in the world, as <see cref="MoveHandle.Arrow"/> has it for a position. It's null
    /// when it doesn't show.
    /// </summary>
    public static (Vector3 From, Vector3 To)? Line(in Camera camera, float screenHeight, in HandlePlace place, int axis) =>
        MoveHandle.Line(camera, screenHeight, place.Origin, place.Own(axis));

    /// <summary>
    /// The part a point on a screen of this size is on, or null when it's on none of them. In the middle, where the lines
    /// meet, it's the box there.
    /// </summary>
    public static int? At(in Camera camera, Vector2 screen, in HandlePlace place, Vector2 point)
    {
        if (camera.Pixel(place.Origin, screen) is not { } middle)
        {
            return null;
        }

        if (Vector2.Distance(point, middle) < MiddleReach)
        {
            return All;
        }

        int? on = null;
        float nearest = MoveHandle.Reach;
        for (int axis = 0; axis < 3; axis++)
        {
            if (Line(camera, screen.Y, place, axis) is { } line
                && camera.Pixel(line.To, screen) is { } end
                && SceneHandle.Distance(point, middle, end) is var distance && distance < nearest)
            {
                (on, nearest) = (axis, distance);
            }
        }

        return on;
    }

    /// <summary>
    /// How many times its size a drag of an axis' box from one line of sight to another makes an entity, or null when that
    /// says nothing useful. A drag as long as the handle doubles it. It can be zero or less, when the drag goes past the
    /// middle.
    /// </summary>
    public static float? Times(in Camera camera, float screenHeight, in HandlePlace place, int axis, Ray from, Ray to)
    {
        var way = Vector3.Normalize(place.Own(axis));
        return HandleSize.UnitAt(camera, screenHeight, place.Origin) is { } unit
            && MoveHandle.Along(place.Origin, way, to) - MoveHandle.Along(place.Origin, way, from) is { } along
                ? 1f + along / (MoveHandle.ArrowLength * unit)
                : null;
    }

    /// <summary>
    /// How many times its size a drag of the box in the middle makes an entity: more to the right and up, and less to the
    /// left and down. The box has no line of its own to go along.
    /// </summary>
    public static float Times(Vector2 from, Vector2 to) => 1f + (to.X - from.X - (to.Y - from.Y)) / MoveHandle.ArrowLength;

    /// <summary>Draws the parts that show, with the lit one over the others where they meet.</summary>
    public static void Draw(DebugCanvas debug, in Camera camera, in HandlePlace place, HandleLook look)
    {
        if (HandleSize.UnitAt(camera, look.ScreenHeight, place.Origin) is not { } unit)
        {
            return;
        }

        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up)) * unit;
        var up = Vector3.Cross(right, forward);
        foreach (int axis in SceneHandle.LitLast(look.Lit))
        {
            if (Line(camera, look.ScreenHeight, place, axis) is { } line)
            {
                bool lit = axis == look.Lit;
                var color = SceneHandle.ColorOf(axis, lit);
                debug.Line(line.From, line.To, color, new DebugLook(Thickness: lit ? 5f : 3f, OnTop: true));
                Box(line.To, BoxSize, color);
            }
        }

        Box(place.Origin, MiddleSize, look.Lit == All ? Color.White : MiddleColor);

        // A square that faces the camera, out of lines close enough together to look solid.
        void Box(Vector3 center, float size, Color color)
        {
            for (int i = 0; i < BoxLines; i++)
            {
                var row = center + up * (size * ((i + 0.5f) / BoxLines - 0.5f));
                debug.Line(row - right * (size / 2f), row + right * (size / 2f), color, new DebugLook(Thickness: 2f, OnTop: true));
            }
        }
    }
}
