using System.Numerics;
using Super;

namespace SuperEditor.SceneView;

/// <summary>
/// The scene view's own camera, free of anything in the scene. It looks at a pivot from a distance, and every move is
/// one of the ways an editor's camera moves: round the pivot, turning on the spot, sliding sideways, in and out, and
/// flying. It sees with perspective, or straight along an axis without, where the distance only says how much it shows:
/// as much as there is to see at the pivot's distance with perspective, so what's there keeps its size between the two.
/// </summary>
public sealed class SceneCamera
{
    public const float MinDistance = 0.05f;
    public const float MaxDistance = 5000f;

    /// <summary>How far a pixel of mouse turns the camera, in radians.</summary>
    private const float TurnPerPixel = 0.005f;

    /// <summary>How much nearer one notch of the wheel brings the camera, as a share of its distance.</summary>
    private const float ZoomStep = 0.85f;

    /// <summary>Short of straight up and down, where left and right would stop meaning anything.</summary>
    private const float PitchLimit = 89f * MathF.PI / 180f;

    /// <summary>How much further away than touching a framed thing's edges the camera stands.</summary>
    private const float FrameMargin = 1.2f;

    /// <summary>The smallest thing the camera frames, so framing a point doesn't put the camera inside it.</summary>
    private const float SmallestFramed = 0.5f;

    /// <summary>
    /// How far from the pivot a camera with no perspective stands: many times what it shows, and at least this far. It draws
    /// nothing behind itself, so whatever is above the pivot has to be in front of it too.
    /// </summary>
    private const float LeastStandoff = 1000f;
    private const float StandoffShare = 4f;

    /// <summary>The camera that was looked through last, for as long as this one hasn't moved since.</summary>
    private Camera? _through;

    /// <summary>The angles that the last perspective had, for going back to it.</summary>
    private (float Yaw, float Pitch) _perspective;

    /// <summary>What the camera looks at and turns round.</summary>
    public Vector3 Pivot
    {
        get;
        set => Move(ref field, value);
    }

    /// <summary>The angle round the pivot, in radians. At zero the camera is on the pivot's +z side.</summary>
    public float Yaw
    {
        get;
        set => Move(ref field, value);
    } = 0.6f;

    /// <summary>How far above the pivot the camera is, in radians.</summary>
    public float Pitch
    {
        get;
        set => Move(ref field, value);
    } = 0.45f;

    public float Distance
    {
        get;
        set => Move(ref field, value);
    } = 12f;

    /// <summary>Which side it looks from. <see cref="LookFrom"/> changes it, and turning goes back to perspective.</summary>
    public CameraView View { get; private set; }

    /// <summary>Whether it sees with no perspective, so that things are as big however far away they are.</summary>
    public bool IsFlat => View != CameraView.Perspective;

    /// <summary>The angle the view covers from top to bottom, in radians.</summary>
    public float FieldOfView { get; set; } = 50f * MathF.PI / 180f;

    /// <summary>
    /// Where it stands. Without perspective that's far behind everything, and says nothing of how much it shows.
    /// </summary>
    public Vector3 Position => Pivot + Back * (IsFlat ? Standoff : Distance);

    /// <summary>The camera the view is drawn and clicked with.</summary>
    public Camera Current => _through ?? (IsFlat
        ? Camera.Orthographic(Position, Pivot, Shown) with { FieldOfView = FieldOfView, Reach = Standoff * 2f }
        : new Camera(Position, Pivot, FieldOfView));

    /// <summary>
    /// Where it sees from and what it looks at, for another camera to do the same. Without perspective that's from as far
    /// off as one with it would show as much.
    /// </summary>
    public (Vector3 Eye, Vector3 Target) Sight => _through is { } camera ? (camera.Position, camera.Target) : (Pivot + Back * Distance, Pivot);

    /// <summary>How many units of the world show from the bottom of the view to its top, at the pivot.</summary>
    private float Shown => 2f * Distance * MathF.Tan(FieldOfView / 2f);

    private float Standoff => MathF.Max(Distance * StandoffShare, LeastStandoff);

    /// <summary>From the pivot towards the camera, one unit long.</summary>
    private Vector3 Back => new(MathF.Sin(Yaw) * MathF.Cos(Pitch), MathF.Sin(Pitch), MathF.Cos(Yaw) * MathF.Cos(Pitch));

    /// <summary>To the right in the view, one unit long. It's level, and goes by the yaw alone so that it's there straight above the pivot too.</summary>
    private Vector3 Right => new(MathF.Cos(Yaw), 0f, -MathF.Sin(Yaw));

    /// <summary>
    /// Looks straight along an axis at the same pivot, with no perspective and as much in view as before, or with
    /// perspective again from the angle that last had.
    /// </summary>
    public void LookFrom(CameraView view)
    {
        if (!IsFlat)
        {
            _perspective = (Yaw, Pitch);
        }

        if (CameraViews.AnglesOf(view) is { } angles)
        {
            (Yaw, Pitch) = angles;
        }
        else if (IsFlat)
        {
            (Yaw, Pitch) = _perspective;
        }

        View = view;
        _through = null;
    }

    /// <summary>Stands where a point is and looks at another one, with perspective.</summary>
    public void Place(Vector3 position, Vector3 target)
    {
        var back = position - target;
        float distance = back.Length();
        if (distance > 0f)
        {
            // Straight above or below there's no way round to go by, so it keeps the one it has.
            Yaw = back.X == 0f && back.Z == 0f ? Yaw : MathF.Atan2(back.X, back.Z);
            Pitch = Math.Clamp(MathF.Asin(Math.Clamp(back.Y / distance, -1f, 1f)), -PitchLimit, PitchLimit);
        }

        Pivot = target;
        Distance = Math.Clamp(distance, MinDistance, MaxDistance);
        View = CameraView.Perspective;
        _through = null;
    }

    /// <summary>
    /// Shows exactly what another camera does, such as one of the scene's own, however wide that sees and with or without
    /// perspective. The next move goes on from there as this camera, with the angle this one covers.
    /// </summary>
    public void LookThrough(in Camera camera)
    {
        Place(camera.Position, camera.Target);
        _through = camera;
    }

    /// <summary>All that says where it stands and which way it looks, to go back to with <see cref="Restore"/>. How wide it sees isn't part of it.</summary>
    public CameraPlace Kept => new(Pivot, Yaw, Pitch, Distance, View, _perspective, _through);

    /// <summary>Stands and looks as it did when this was kept.</summary>
    public void Restore(CameraPlace place)
    {
        (Pivot, Yaw, Pitch, Distance) = (place.Pivot, place.Yaw, place.Pitch, place.Distance);
        View = place.View;
        _perspective = place.Perspective;
        _through = place.Through;
    }

    /// <summary>Changes one of the numbers that say where it stands, which ends looking through another camera.</summary>
    private void Move<T>(ref T field, T value)
        where T : struct, IEquatable<T>
    {
        if (!field.Equals(value))
        {
            field = value;
            _through = null;
        }
    }

    /// <summary>
    /// Turns round the pivot as the mouse drags: the scene follows the hand. A view straight along an axis goes on from
    /// there with perspective.
    /// </summary>
    public void Orbit(Vector2 pixels)
    {
        // A button that only went down hasn't turned anything yet, and leaves no view.
        if (pixels == Vector2.Zero)
        {
            return;
        }

        View = CameraView.Perspective;
        Yaw -= pixels.X * TurnPerPixel;
        Pitch = Math.Clamp(Pitch + pixels.Y * TurnPerPixel, -PitchLimit, PitchLimit);
    }

    /// <summary>
    /// Turns on the spot as the mouse moves, as a head does: the camera stays and the pivot swings round it. It leaves a
    /// view straight along an axis as <see cref="Orbit"/> does.
    /// </summary>
    public void Look(Vector2 pixels)
    {
        if (pixels == Vector2.Zero)
        {
            return;
        }

        View = CameraView.Perspective;
        var eye = Position;
        Orbit(pixels);
        Pivot = eye - Back * Distance;
    }

    /// <summary>
    /// Slides sideways and up and down as the mouse drags, so what's at the pivot's distance stays under the cursor in
    /// a view <paramref name="viewHeight"/> pixels tall.
    /// </summary>
    public void Pan(Vector2 pixels, float viewHeight)
    {
        if (viewHeight <= 0f)
        {
            return;
        }

        float unitsPerPixel = Shown / viewHeight;
        var right = Right;
        var up = Vector3.Cross(right, -Back);
        Pivot += (up * pixels.Y - right * pixels.X) * unitsPerPixel;
    }

    /// <summary>Moves towards the pivot by this many notches of the wheel, and away for a negative number.</summary>
    public void Zoom(float notches) => Distance = Math.Clamp(Distance * MathF.Pow(ZoomStep, notches), MinDistance, MaxDistance);

    /// <summary>
    /// Zooms as <see cref="Zoom"/> does, but towards what's on a line of sight of <see cref="Current"/>, so what's there at
    /// the pivot's distance stays where it is in the view.
    /// </summary>
    public void ZoomTowards(Ray sight, float notches)
    {
        float along = Vector3.Dot(sight.Direction, -Back);
        if (along <= 0f)
        {
            return;
        }

        var aim = sight.Origin + sight.Direction * (Vector3.Dot(Pivot - sight.Origin, -Back) / along);
        float before = Distance;
        Zoom(notches);
        Pivot += (aim - Pivot) * (1f - Distance / before);
    }

    /// <summary>
    /// Flies the camera and its pivot together: <paramref name="move"/> is how far to the right, up and forwards as the
    /// camera sees it, in world units, so all three tilt along with it. Without perspective nothing gets bigger by going
    /// towards it, so forwards shows less there.
    /// </summary>
    public void Fly(Vector3 move)
    {
        var right = Right;
        Pivot += right * move.X + Vector3.Cross(right, -Back) * move.Y;
        if (IsFlat)
        {
            Distance = Math.Clamp(Distance - move.Z, MinDistance, MaxDistance);
        }
        else
        {
            Pivot -= Back * move.Z;
        }
    }

    /// <summary>
    /// Slides sideways until a point is in the middle of the view, and turns round that point from then on. It gets no
    /// nearer or further, and the camera doesn't turn.
    /// </summary>
    public void Center(Vector3 point)
    {
        // Without perspective it shows as much whatever it stands before.
        float depth = IsFlat ? Distance : Vector3.Dot(point - Position, -Back);
        Pivot = point;
        Distance = Math.Clamp(depth, MinDistance, MaxDistance);
    }

    /// <summary>Looks at a ball from far enough away to see all of it, without turning.</summary>
    public void Frame(Vector3 center, float radius)
    {
        Pivot = center;
        float half = FieldOfView / 2f;
        float fits = MathF.Max(radius, SmallestFramed) / (IsFlat ? MathF.Tan(half) : MathF.Sin(half)) * FrameMargin;
        Distance = Math.Clamp(fits, MinDistance, MaxDistance);
    }
}

/// <summary>Where a <see cref="SceneCamera"/> stands and which way it looks.</summary>
/// <param name="Perspective">The angles it goes back to when it sees with perspective again.</param>
/// <param name="Through">The scene's own camera that it looks through, or null.</param>
public readonly record struct CameraPlace(
    Vector3 Pivot, float Yaw, float Pitch, float Distance, CameraView View, (float Yaw, float Pitch) Perspective, Camera? Through);
