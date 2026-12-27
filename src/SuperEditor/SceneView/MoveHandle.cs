using System.Numerics;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// The shape of the move handle, with no state: three arrows from an entity along the axes its position is counted in,
/// which of them a point on the screen is on, and where along one a line of sight comes nearest. An axis is its number:
/// 0 for x, 1 for y and 2 for z. A screen here is the scene view's picture in interface units, with its top left at zero.
/// </summary>
public static class MoveHandle
{
    /// <summary>How long an arrow seen from the side is, in interface units, however far away the entity is.</summary>
    public const float ArrowLength = 84f;

    /// <summary>How far from an arrow a point still counts as on it, in interface units.</summary>
    public const float Reach = 6f;

    /// <summary>
    /// The least an axis may be turned away from the line of sight, as the sine of the angle between them, which is
    /// about six degrees. Nearer to it than that, a small move of the mouse is a long way along the axis, so such an
    /// arrow doesn't show, and a drag goes no further: at most ten times as far as the entity is from the camera.
    /// </summary>
    public const float EndOn = 0.1f;

    /// <summary>How long and how wide an arrow's head is, in interface units.</summary>
    private const float HeadLength = 17f;
    private const float HeadRadius = 5.5f;

    /// <summary>How many lines a head is drawn with, which is enough for them to run together.</summary>
    private const int HeadLines = 16;

    /// <summary>
    /// Where the handle of the entity at a path stands, whichever handle it is, or null when it has none. Only one of the scene's own entities
    /// has one, as another scene's file says where the entities inside a placed scene are, and only with a transform,
    /// which can be the one of the entity whose place it took. How far it's turned is as the files have it.
    /// A parent squashed flat gives no way to count a position from it.
    /// </summary>
    public static HandlePlace? Of(WholeScene? whole, IReadOnlyList<PlacedEntity> placed, string? path)
    {
        return path is not null && whole?.Scene.Find(path) is { } entity && SceneTransform.Values(entity) is { } values ? Of(placed, path, values) : null;
    }

    /// <summary>The same for one of these entities whose transform is known.</summary>
    internal static HandlePlace? Of(IReadOnlyList<PlacedEntity> placed, string key, TransformValues values)
    {
        if (ScenePlacement.Find(placed, key) is not { } found || found.Owner != key)
        {
            return null;
        }

        var parent = found.Parent is { } above ? ScenePlacement.Find(placed, above)?.World : Matrix4x4.Identity;
        return parent is { } world && Matrix4x4.Invert(world, out _) ? new HandlePlace(found.World.Translation, world, values.Rotation) : null;
    }

    /// <summary>
    /// An arrow from end to end in the world, as long as it takes to be <see cref="ArrowLength"/> on a screen this tall,
    /// or null when it doesn't show: the entity is behind the camera, or the axis points nearly straight at it.
    /// </summary>
    public static (Vector3 From, Vector3 To)? Arrow(in Camera camera, float screenHeight, in HandlePlace place, int axis) =>
        Line(camera, screenHeight, place.Origin, place.Unit(axis));

    /// <summary>The same for a line from a point that way, however long <paramref name="way"/> is.</summary>
    internal static (Vector3 From, Vector3 To)? Line(in Camera camera, float screenHeight, Vector3 origin, Vector3 way)
    {
        var direction = Vector3.Normalize(way);
        return HandleSize.UnitAt(camera, screenHeight, origin) is { } unit
            && Vector3.Cross(HandleSize.Sight(camera, origin), direction).Length() >= EndOn
                ? (origin, origin + direction * (ArrowLength * unit))
                : null;
    }

    /// <summary>The arrow nearest to a point on a screen of this size, or null when the point is on none of them.</summary>
    public static int? At(in Camera camera, Vector2 screen, in HandlePlace place, Vector2 point)
    {
        int? on = null;
        float nearest = Reach;
        for (int axis = 0; axis < 3; axis++)
        {
            if (Arrow(camera, screen.Y, place, axis) is { } arrow
                && SceneHandle.Distance(camera, screen, arrow, point) is { } distance && distance < nearest)
            {
                (on, nearest) = (axis, distance);
            }
        }

        return on;
    }

    /// <summary>
    /// How far along a line from <paramref name="origin"/> it comes nearest to a line of sight, or null when that says
    /// nothing useful: the two run nearly the same way, or they come nearest behind the camera. Both directions are one
    /// unit long.
    /// </summary>
    public static float? Along(Vector3 origin, Vector3 direction, Ray sight)
    {
        float together = Vector3.Dot(direction, sight.Direction);
        float apart = 1f - together * together;
        if (apart < EndOn * EndOn)
        {
            return null;
        }

        var between = origin - sight.Origin;
        float onLine = Vector3.Dot(between, direction);
        float onSight = Vector3.Dot(between, sight.Direction);
        return onSight - together * onLine > 0f ? (together * onSight - onLine) / apart : null;
    }

    /// <summary>
    /// How much further along such a line a drag got from one line of sight to another, or null when either says nothing
    /// useful.
    /// </summary>
    internal static float? Along(Vector3 origin, Vector3 direction, Ray from, Ray to) => Along(origin, direction, to) - Along(origin, direction, from);

    /// <summary>
    /// Draws the arrows that show, the lit one last so that it's over the others where they meet. Each is a line, and a
    /// cone at its end whose lines are close enough together to look solid.
    /// </summary>
    public static void Draw(DebugCanvas debug, in Camera camera, in HandlePlace place, HandleLook look)
    {
        var head = new DebugLook(Thickness: 2f, OnTop: true);
        foreach (int axis in SceneHandle.LitLast(look.Lit))
        {
            if (Arrow(camera, look.ScreenHeight, place, axis) is not { } arrow)
            {
                continue;
            }

            bool lit = axis == look.Lit;
            var color = SceneHandle.ColorOf(axis, lit);
            var unit = (arrow.To - arrow.From) / ArrowLength;
            var neck = arrow.To - unit * HeadLength;
            debug.Line(arrow.From, neck, color, SceneHandle.LineOf(lit));

            var side = Vector3.Cross(unit, MathF.Abs(unit.Y) < 0.9f * unit.Length() ? Vector3.UnitY : Vector3.UnitX);
            side = Vector3.Normalize(side) * unit.Length() * HeadRadius;
            var up = Vector3.Cross(Vector3.Normalize(unit), side);
            var before = neck + side;
            for (int i = 1; i <= HeadLines; i++)
            {
                float angle = i * MathF.Tau / HeadLines;
                var rim = neck + side * MathF.Cos(angle) + up * MathF.Sin(angle);
                debug.Line(arrow.To, rim, color, head);
                debug.Line(before, rim, color, head);
                before = rim;
            }
        }
    }
}
