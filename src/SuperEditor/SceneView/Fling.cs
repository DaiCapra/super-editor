using System.Numerics;
using Super;

namespace SuperEditor.SceneView;

/// <summary>How something flies off that's let go of while it's dragged, along the world's axes.</summary>
/// <param name="Velocity">How fast it goes, in metres per second.</param>
/// <param name="Spin">How fast it turns, as an axis whose length is radians per second.</param>
public readonly record struct Fling(Vector3 Velocity, Vector3 Spin)
{
    /// <summary>The fastest it goes and turns. A small move of the mouse is a long way when the camera is far off.</summary>
    private const float Fastest = 50f;
    private const float FastestSpin = 40f;

    /// <summary>What's slower than this stands still, as a hand is never quite at rest.</summary>
    private const float Slowest = 0.1f;

    /// <summary>How much of the flight is drawn, in seconds.</summary>
    private const float Shown = 0.25f;

    /// <summary>How far from the middle the turn is drawn, in interface units, which is just outside the rotate handle.</summary>
    private const float Radius = RotateHandle.Radius + 14f;

    private const int Pieces = 24;

    private static readonly Color Color = Color.Hex("#FF9D2E");
    private static readonly DebugLook Look = new(Thickness: 4f, OnTop: true);

    /// <summary>A fling this fast at most, or null for one that's too slow to be meant.</summary>
    public static Fling? Of(Vector3 velocity, Vector3 spin) =>
        velocity.Length() < Slowest && spin.Length() < Slowest ? null : new Fling(Limited(velocity, Fastest), Limited(spin, FastestSpin));

    /// <summary>Draws where it goes in the first moment from a place, and how far it turns.</summary>
    internal void Draw(DebugCanvas debug, in Camera camera, float screenHeight, Vector3 from)
    {
        if (Velocity != Vector3.Zero)
        {
            debug.Arrow(from, from + Velocity * Shown, Color, Look);
        }

        if (Spin == Vector3.Zero || HandleSize.UnitAt(camera, screenHeight, from) is not { } unit)
        {
            return;
        }

        var axis = Vector3.Normalize(Spin);
        var first = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX)) * (Radius * unit);
        float turn = MathF.Min(Spin.Length() * Shown, MathF.Tau);
        Span<Vector3> points = stackalloc Vector3[Pieces + 1];
        for (int i = 0; i <= Pieces; i++)
        {
            points[i] = from + Vector3.Transform(first, Quaternion.CreateFromAxisAngle(axis, turn * i / Pieces));
        }

        debug.Path(points, Color, look: Look);
    }

    private static Vector3 Limited(Vector3 speed, float most) => speed.Length() > most ? Vector3.Normalize(speed) * most : speed;
}

/// <summary>Where the mouse was in the last moment of a drag, which says how fast it goes.</summary>
internal sealed class DragPath
{
    /// <summary>How far back it looks, in seconds. It's short enough for a mouse that rests first to count as still.</summary>
    private const float Window = 0.1f;

    private readonly Queue<(float Time, Vector2 At)> _points = [];
    private (float Time, Vector2 At) _last;

    /// <summary>Begins a drag at a point.</summary>
    public void Start(Vector2 at)
    {
        _points.Clear();
        _last = (0f, at);
        _points.Enqueue(_last);
    }

    /// <summary>Notes where the mouse is this much later.</summary>
    public void Add(Vector2 at, float seconds)
    {
        _last = (_last.Time + seconds, at);
        _points.Enqueue(_last);
        while (_points.Count > 1 && _points.Peek().Time < _last.Time - Window - 1e-4f)
        {
            _points.Dequeue();
        }
    }

    /// <summary>Where it went from and to in that moment, and how long that took. That's no time at all for a drag that has just begun.</summary>
    public (Vector2 From, Vector2 To, float Seconds) Last => (_points.Peek().At, _last.At, _last.Time - _points.Peek().Time);
}
