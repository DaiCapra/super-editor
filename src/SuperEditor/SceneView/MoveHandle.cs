using System.Numerics;
using Super;
using SuperEditor.Scenes;
using Scene = SuperEditor.Scenes.Scene;

namespace SuperEditor.SceneView;

/// <summary>One of the three directions the move handle moves an entity in.</summary>
public enum MoveAxis
{
    X,
    Y,
    Z,
}

/// <summary>Where the move handle stands: on an entity, along the axes the entity's position is counted in.</summary>
/// <param name="Origin">The entity's place in the world, where the three arrows start.</param>
/// <param name="Parent">What the position is counted from, as a place in the world: the entity's parent, or the world itself.</param>
public readonly record struct HandlePlace(Vector3 Origin, Matrix4x4 Parent);

/// <summary>What of the move handle isn't in the scene: how big it is and which arrow is lit.</summary>
/// <param name="ScreenHeight">How tall the scene view's picture is in interface units, which the arrows are sized against.</param>
/// <param name="Lit">The arrow under the mouse or being dragged, or null when there's none.</param>
public readonly record struct HandleLook(float ScreenHeight, MoveAxis? Lit);

/// <summary>
/// The shape of the move handle, with no state: three arrows from an entity along the axes its position is counted in,
/// which of them a point on the screen is on, and where along one a line of sight comes nearest. A screen here is the
/// scene view's picture in interface units, with its top left at zero.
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

    /// <summary>How far a lit arrow's colour goes towards white.</summary>
    private const float Lightened = 0.6f;

    private static readonly MoveAxis[] Axes = [MoveAxis.X, MoveAxis.Y, MoveAxis.Z];
    private static readonly DebugLook Line = new(Thickness: 3f, OnTop: true);
    private static readonly DebugLook LitLine = new(Thickness: 5f, OnTop: true);
    private static readonly DebugLook Head = new(Thickness: 2f, OnTop: true);

    /// <summary>
    /// Where the handle of the entity at a path stands, or null when it has none. Only one of the scene's own entities
    /// has one, as another scene's file says where the entities inside a placed scene are, and only with a transform.
    /// A parent squashed flat gives no way to count a position from it.
    /// </summary>
    public static HandlePlace? Of(Scene? scene, IReadOnlyList<PlacedEntity> placed, string? path)
    {
        if (path is null || scene?.Find(path) is not { HasTransform: true } || ScenePlacement.Find(placed, path) is not { } found)
        {
            return null;
        }

        var parent = found.Parent is { } key ? ScenePlacement.Find(placed, key)?.World : Matrix4x4.Identity;
        return parent is { } world && Matrix4x4.Invert(world, out _) ? new HandlePlace(found.World.Translation, world) : null;
    }

    /// <summary>The way an axis points in the world, one unit long, for a position counted from <paramref name="parent"/>.</summary>
    public static Vector3 Direction(in Matrix4x4 parent, MoveAxis axis)
    {
        var unit = Vector3.Zero;
        unit[(int)axis] = 1f;
        return Vector3.Normalize(Vector3.TransformNormal(unit, parent));
    }

    /// <summary>
    /// An arrow from end to end in the world, as long as it takes to be <see cref="ArrowLength"/> on a screen this tall,
    /// or null when it doesn't show: the entity is behind the camera, or the axis points nearly straight at it.
    /// </summary>
    public static (Vector3 From, Vector3 To)? Arrow(in Camera camera, float screenHeight, in HandlePlace place, MoveAxis axis)
    {
        var sight = place.Origin - camera.Position;
        float depth = Vector3.Dot(sight, Vector3.Normalize(camera.Target - camera.Position));
        if (depth <= 0f || screenHeight <= 0f)
        {
            return null;
        }

        var direction = Direction(place.Parent, axis);
        if (Vector3.Cross(Vector3.Normalize(sight), direction).Length() < EndOn)
        {
            return null;
        }

        float unit = 2f * depth * MathF.Tan(camera.FieldOfView / 2f) / screenHeight;
        return (place.Origin, place.Origin + direction * (ArrowLength * unit));
    }

    /// <summary>The arrow nearest to a point on a screen of this size, or null when the point is on none of them.</summary>
    public static MoveAxis? At(in Camera camera, Vector2 screen, in HandlePlace place, Vector2 point)
    {
        MoveAxis? on = null;
        float nearest = Reach;
        foreach (var axis in Axes)
        {
            if (Arrow(camera, screen.Y, place, axis) is not { } arrow
                || camera.Pixel(arrow.From, screen) is not { } from
                || camera.Pixel(arrow.To, screen) is not { } to)
            {
                continue;
            }

            float distance = Distance(point, from, to);
            if (distance < nearest)
            {
                nearest = distance;
                on = axis;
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

    /// <summary>A place in the world as a position counted from a parent, or null when the parent is squashed flat.</summary>
    public static Vector3? CountedFrom(in Matrix4x4 parent, Vector3 place) =>
        Matrix4x4.Invert(parent, out var inverse) ? Vector3.Transform(place, inverse) : null;

    /// <summary>Draws the arrows that show, the lit one last so that it's over the others where they meet.</summary>
    public static void Draw(DebugCanvas debug, in Camera camera, in HandlePlace place, in HandleLook look)
    {
        foreach (var axis in Axes)
        {
            if (axis != look.Lit)
            {
                Draw(debug, camera, place, look.ScreenHeight, axis, lit: false);
            }
        }

        if (look.Lit is { } over)
        {
            Draw(debug, camera, place, look.ScreenHeight, over, lit: true);
        }
    }

    /// <summary>One arrow: a line, and a cone at its end whose lines are close enough together to look solid.</summary>
    private static void Draw(DebugCanvas debug, in Camera camera, in HandlePlace place, float screenHeight, MoveAxis axis, bool lit)
    {
        if (Arrow(camera, screenHeight, place, axis) is not { } arrow)
        {
            return;
        }

        var color = AxisColors.Of((int)axis);
        if (lit)
        {
            color = color.Mix(Color.White, Lightened);
        }

        var unit = (arrow.To - arrow.From) / ArrowLength;
        var neck = arrow.To - unit * HeadLength;
        debug.Line(arrow.From, neck, color, lit ? LitLine : Line);

        var side = Vector3.Cross(unit, MathF.Abs(unit.Y) < 0.9f * unit.Length() ? Vector3.UnitY : Vector3.UnitX);
        side = Vector3.Normalize(side) * unit.Length() * HeadRadius;
        var up = Vector3.Cross(Vector3.Normalize(unit), side);
        var before = neck + side;
        for (int i = 1; i <= HeadLines; i++)
        {
            float angle = i * MathF.Tau / HeadLines;
            var rim = neck + side * MathF.Cos(angle) + up * MathF.Sin(angle);
            debug.Line(arrow.To, rim, color, Head);
            debug.Line(before, rim, color, Head);
            before = rim;
        }
    }

    /// <summary>How far a point is from the nearest place on the line between two others.</summary>
    private static float Distance(Vector2 point, Vector2 from, Vector2 to)
    {
        var line = to - from;
        float length = line.LengthSquared();
        float share = length > 0f ? Math.Clamp(Vector2.Dot(point - from, line) / length, 0f, 1f) : 0f;
        return Vector2.Distance(point, from + line * share);
    }
}
