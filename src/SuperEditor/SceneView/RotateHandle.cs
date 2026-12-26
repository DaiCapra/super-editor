using System.Numerics;
using Super;

namespace SuperEditor.SceneView;

/// <summary>A ring of the rotate handle in the world.</summary>
/// <param name="First">From the middle to where the ring's angle is zero.</param>
/// <param name="Second">
/// From the middle to where the angle is a quarter turn. The two are as long as each other and at right angles, unless the
/// entity's parent is squashed: a turn counted from that runs along an oval.
/// </param>
public readonly record struct HandleRing(Vector3 Origin, Vector3 First, Vector3 Second)
{
    /// <summary>What the ring goes round, one unit long. Seen against it, the angle rises anticlockwise.</summary>
    public Vector3 Axis => Vector3.Normalize(Vector3.Cross(First, Second));

    /// <summary>Where the ring is at an angle in radians, counted from its middle.</summary>
    public Vector3 At(float angle) => First * MathF.Cos(angle) + Second * MathF.Sin(angle);

    /// <summary>
    /// The angle in radians where a line of sight goes through the ring's plane, or null when it goes through it too near
    /// the middle to say, behind the camera or not at all.
    /// </summary>
    public float? AngleOf(Ray sight)
    {
        float towards = Vector3.Dot(sight.Direction, Axis);
        float along = Vector3.Dot(Origin - sight.Origin, Axis) / towards;
        if (towards == 0f || along <= 0f)
        {
            return null;
        }

        // How much of the two spokes it takes to get there, which needn't be at right angles.
        var from = sight.Origin + sight.Direction * along - Origin;
        float first = First.LengthSquared();
        float second = Second.LengthSquared();
        float both = Vector3.Dot(First, Second);
        float onFirst = Vector3.Dot(from, First);
        float onSecond = Vector3.Dot(from, Second);
        float apart = first * second - both * both;
        var share = new Vector2(onFirst * second - onSecond * both, onSecond * first - onFirst * both) / apart;
        return share.Length() > NearestToMiddle ? MathF.Atan2(share.Y, share.X) : null;
    }

    /// <summary>The nearest to its middle that a place still has an angle, against the size of the ring.</summary>
    private const float NearestToMiddle = 0.05f;
}

/// <summary>
/// The shape of the rotate handle, with no state: a ring round an entity for each of the three numbers its rotation has
/// in the file, which of them a point on the screen is on, and how far a drag turns one. A file's turn is round z first,
/// then x, then y, so the ring for y goes round the parent's y, the one for x round where that turn takes x, and the one
/// for z round the entity's own z. That way a ring always changes its own number and leaves the other two.
/// </summary>
public static class RotateHandle
{
    /// <summary>How far a ring is from the entity, in interface units, however far away the entity is.</summary>
    public const float Radius = 76f;

    /// <summary>
    /// The least a ring may be turned towards the camera for a drag to go by where in it the mouse is, as the sine of the
    /// angle, which is about twelve degrees. One that's nearer to being seen from its edge is a line on the screen, and is
    /// turned by a drag along that.
    /// </summary>
    public const float EdgeOn = 0.2f;

    /// <summary>
    /// How far behind the entity a ring still shows, against its radius. The far half would only be in the way, and a
    /// little of it is what makes a ring that nearly faces the camera whole.
    /// </summary>
    private const float FarSide = 0.15f;

    /// <summary>How many straight pieces a ring is drawn and hit as.</summary>
    private const int Pieces = 64;

    /// <summary>The ring for an axis, one unit from the entity in its widest place.</summary>
    public static HandleRing Ring(in HandlePlace place, int axis)
    {
        var outer = axis switch
        {
            0 => new Vector3(0f, place.Rotation.Y, 0f),
            1 => Vector3.Zero,
            _ => place.Rotation with { Z = 0f },
        };
        var first = place.InWorld((axis + 1) % 3, outer);
        var second = place.InWorld((axis + 2) % 3, outer);
        float widest = MathF.Max(first.Length(), second.Length());
        return new HandleRing(place.Origin, first / widest, second / widest);
    }

    /// <summary>The ring nearest to a point on a screen of this size, or null when the point is on none of them.</summary>
    public static int? At(in Camera camera, Vector2 screen, in HandlePlace place, Vector2 point)
    {
        int? on = null;
        float nearest = MoveHandle.Reach;
        for (int axis = 0; axis < 3; axis++)
        {
            foreach (var (from, to) in Shown(camera, screen.Y, Ring(place, axis)))
            {
                if (camera.Pixel(from, screen) is { } start
                    && camera.Pixel(to, screen) is { } end
                    && SceneHandle.Distance(point, start, end) is var distance && distance < nearest)
                {
                    (on, nearest) = (axis, distance);
                }
            }
        }

        return on;
    }

    /// <summary>
    /// How many degrees further round the ring a drag got from one line of sight to another, or null when that says
    /// nothing useful. It's never more than half a turn either way, but for a ring that's seen from its edge.
    /// </summary>
    public static float? Turned(in Camera camera, float screenHeight, in HandlePlace place, int axis, Ray from, Ray to)
    {
        if (HandleSize.UnitAt(camera, screenHeight, place.Origin) is not { } unit)
        {
            return null;
        }

        var ring = Ring(place, axis);
        var sight = HandleSize.Sight(camera, ring.Origin);
        if (MathF.Abs(Vector3.Dot(ring.Axis, sight)) >= EdgeOn)
        {
            return ring.AngleOf(to) - ring.AngleOf(from) is { } turned ? float.RadiansToDegrees(MathF.IEEERemainder(turned, MathF.Tau)) : null;
        }

        // The place on the ring that's nearest to the camera goes along with the mouse, as when a wheel is pushed.
        float front = MathF.Atan2(-Vector3.Dot(ring.Second, sight), -Vector3.Dot(ring.First, sight));
        var way = ring.At(front + MathF.PI / 2f) * (Radius * unit);
        var line = Vector3.Normalize(way);
        return MoveHandle.Along(ring.Origin, line, to) - MoveHandle.Along(ring.Origin, line, from) is { } along
            ? float.RadiansToDegrees(along / way.Length())
            : null;
    }

    /// <summary>
    /// The straight pieces of a ring that show, each from end to end in the world, at the size it has on a screen this
    /// tall. There are none for an entity behind the camera.
    /// </summary>
    private static IEnumerable<(Vector3 From, Vector3 To)> Shown(Camera camera, float screenHeight, HandleRing ring)
    {
        if (HandleSize.UnitAt(camera, screenHeight, ring.Origin) is not { } unit)
        {
            yield break;
        }

        var sight = HandleSize.Sight(camera, ring.Origin);
        var before = ring.At(0f);
        for (int i = 1; i <= Pieces; i++)
        {
            var next = ring.At(i * MathF.Tau / Pieces);
            if (Vector3.Dot(before + next, sight) / 2f <= FarSide)
            {
                yield return (ring.Origin + before * (Radius * unit), ring.Origin + next * (Radius * unit));
            }

            before = next;
        }
    }

    /// <summary>Draws the part of each ring that shows, the lit one last so that it's over the others where they cross.</summary>
    public static void Draw(DebugCanvas debug, in Camera camera, in HandlePlace place, HandleLook look)
    {
        foreach (int axis in SceneHandle.LitLast(look.Lit))
        {
            bool lit = axis == look.Lit;
            var color = SceneHandle.ColorOf(axis, lit);
            foreach (var (from, to) in Shown(camera, look.ScreenHeight, Ring(place, axis)))
            {
                debug.Line(from, to, color, new DebugLook(Thickness: lit ? 5f : 3f, OnTop: true));
            }
        }
    }
}
