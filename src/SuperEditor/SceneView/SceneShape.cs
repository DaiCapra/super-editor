using System.Numerics;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// A number of a component that a point on its shape changes when it's dragged, such as a light's range.
/// </summary>
/// <param name="Field">The field that has it, in the component.</param>
/// <param name="Element">Which of the field's three numbers it is, or null for a field that's one number.</param>
/// <param name="Values">All three as they are, or the one number for each of them.</param>
/// <param name="At">Where the point is in the world.</param>
/// <param name="Way">The way in the world that makes the number bigger, one unit long.</param>
/// <param name="PerUnit">How much bigger it gets for each unit of the world that way.</param>
public sealed record ShapeGrip(string Field, int? Element, Vector3 Values, Vector3 At, Vector3 Way, float PerUnit)
{
    /// <summary>The least a drag makes of it, as a shape of no size can't be taken hold of again.</summary>
    public const float Least = 0.01f;

    /// <summary>The number as it is.</summary>
    public float Number => Values[Element ?? 0];

    /// <summary>The whole field as a file has it, with another number in place of this one.</summary>
    public string Json(float number) =>
        Element is { } element ? SceneTransform.Json(Values.WithElement(element, number)) : SceneTransform.Number(number);
}

/// <summary>What a component covers in the world, such as how far a light reaches, as the lines that show it.</summary>
public abstract record SceneShape(Color Color)
{
    /// <summary>The points on it that can be dragged.</summary>
    public IReadOnlyList<ShapeGrip> Grips { get; init; } = [];

    public abstract void Draw(DebugCanvas debug, DebugLook look);

    /// <summary>A straight line from each point to the next.</summary>
    protected void Curve(DebugCanvas debug, int pieces, Func<float, Vector3> at, DebugLook look)
    {
        Span<Vector3> points = stackalloc Vector3[pieces + 1];
        for (int i = 0; i <= pieces; i++)
        {
            points[i] = at((float)i / pieces);
        }

        debug.Path(points, Color, look: look);
    }
}

/// <summary>A ball, as the three circles round its axes.</summary>
public sealed record BallShape(Vector3 Center, float Radius, Color Color) : SceneShape(Color)
{
    public override void Draw(DebugCanvas debug, DebugLook look) => debug.Sphere(Center, Radius, Color, look);
}

/// <summary>A box, as the cube one unit wide moved by <paramref name="Box"/>.</summary>
public sealed record BoxShape(Matrix4x4 Box, Color Color) : SceneShape(Color)
{
    public override void Draw(DebugCanvas debug, DebugLook look) => debug.Box(Box, Color, look);
}

/// <summary>A capsule between the middles of its two round ends.</summary>
public sealed record CapsuleShape(Vector3 From, Vector3 To, float Radius, Color Color) : SceneShape(Color)
{
    public override void Draw(DebugCanvas debug, DebugLook look) => debug.Capsule(From, To, Radius, Color, look);
}

/// <summary>What a light with a cone reaches: everything nearer than its range and within an angle of the way it points.</summary>
/// <param name="Forward">The way it points, one unit long.</param>
/// <param name="Angle">From the middle to the edge, in radians.</param>
public sealed record ConeShape(Vector3 Tip, Vector3 Forward, float Range, float Angle, Color Color) : SceneShape(Color)
{
    public override void Draw(DebugCanvas debug, DebugLook look)
    {
        var side = Vector3.Normalize(Vector3.Cross(Forward, MathF.Abs(Forward.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
        var up = Vector3.Cross(side, Forward);
        debug.Circle(Tip + Forward * (Range * MathF.Cos(Angle)), Forward, Range * MathF.Sin(Angle), Color, look);
        foreach (var across in new[] { side, up })
        {
            // The far end is part of a ball, so it goes round from one edge over the middle to the other.
            Curve(debug, 16, share => On(across, (share * 2f - 1f) * Angle), look);
            debug.Line(Tip, On(across, Angle), Color, look);
            debug.Line(Tip, On(across, -Angle), Color, look);
        }

        Vector3 On(Vector3 across, float angle) => Tip + (Forward * MathF.Cos(angle) + across * MathF.Sin(angle)) * Range;
    }
}

/// <summary>
/// What a camera sees up to its target, on a screen of the usual shape, with a line to the target. The triangle over it says
/// which way is up.
/// </summary>
public sealed record FrustumShape(Camera Camera, Color Color) : SceneShape(Color)
{
    /// <summary>The shape that most screens have, as nothing in a scene says which one the game gets.</summary>
    private static readonly Vector2 Screen = new(16f, 9f);

    public override void Draw(DebugCanvas debug, DebugLook look)
    {
        var forward = Vector3.Normalize(Camera.Target - Camera.Position);
        float reach = Vector3.Distance(Camera.Position, Camera.Target);
        Span<Vector3> near = stackalloc Vector3[4];
        Span<Vector3> far = stackalloc Vector3[4];
        ReadOnlySpan<Vector2> corners = [Vector2.Zero, new(Screen.X, 0f), Screen, new(0f, Screen.Y)];
        for (int i = 0; i < 4; i++)
        {
            var ray = Camera.Ray(corners[i], Screen);
            near[i] = ray.Origin;
            far[i] = ray.Origin + ray.Direction * (reach / Vector3.Dot(ray.Direction, forward));
            debug.Line(near[i], far[i], Color, look);
        }

        debug.Line(Camera.Position, Camera.Target, Color, look);
        debug.Path(far, Color, closed: true, look);
        if (Camera.IsOrthographic)
        {
            debug.Path(near, Color, closed: true, look);
        }

        var top = far[1] - far[0];
        var up = Vector3.Normalize(far[0] - far[3]) * (top.Length() * 0.12f);
        debug.Path([far[0] + top * 0.4f + up * 0.2f, far[0] + top * 0.5f + up, far[0] + top * 0.6f + up * 0.2f], Color, closed: true, look);
    }
}
