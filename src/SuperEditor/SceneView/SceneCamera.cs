using System.Numerics;
using Super;

namespace SuperEditor.SceneView;

/// <summary>
/// The scene view's own camera, free of anything in the scene. It looks at a pivot from a distance, and every move is
/// one of the ways an editor's camera moves: round the pivot, turning on the spot, sliding sideways, in and out, and
/// flying.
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

    /// <summary>What the camera looks at and turns round.</summary>
    public Vector3 Pivot { get; set; }

    /// <summary>The angle round the pivot, in radians. At zero the camera is on the pivot's +z side.</summary>
    public float Yaw { get; set; } = 0.6f;

    /// <summary>How far above the pivot the camera is, in radians.</summary>
    public float Pitch { get; set; } = 0.45f;

    public float Distance { get; set; } = 12f;

    /// <summary>The angle the view covers from top to bottom, in radians.</summary>
    public float FieldOfView { get; set; } = 50f * MathF.PI / 180f;

    public Vector3 Position => Pivot + Back * Distance;

    /// <summary>The camera the view is drawn and clicked with.</summary>
    public Camera Current => new(Position, Pivot, FieldOfView);

    /// <summary>From the pivot towards the camera, one unit long.</summary>
    private Vector3 Back => new(MathF.Sin(Yaw) * MathF.Cos(Pitch), MathF.Sin(Pitch), MathF.Cos(Yaw) * MathF.Cos(Pitch));

    private Vector3 Right => Vector3.Normalize(Vector3.Cross(-Back, Vector3.UnitY));

    /// <summary>Turns round the pivot as the mouse drags: the scene follows the hand.</summary>
    public void Orbit(Vector2 pixels)
    {
        Yaw -= pixels.X * TurnPerPixel;
        Pitch = Math.Clamp(Pitch + pixels.Y * TurnPerPixel, -PitchLimit, PitchLimit);
    }

    /// <summary>Turns on the spot as the mouse moves, as a head does: the camera stays and the pivot swings round it.</summary>
    public void Look(Vector2 pixels)
    {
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

        float unitsPerPixel = 2f * Distance * MathF.Tan(FieldOfView / 2f) / viewHeight;
        var right = Right;
        var up = Vector3.Cross(right, -Back);
        Pivot += (up * pixels.Y - right * pixels.X) * unitsPerPixel;
    }

    /// <summary>Moves towards the pivot by this many notches of the wheel, and away for a negative number.</summary>
    public void Zoom(float notches) => Distance = Math.Clamp(Distance * MathF.Pow(ZoomStep, notches), MinDistance, MaxDistance);

    /// <summary>
    /// Flies the camera and its pivot together: <paramref name="move"/> is how far to the right, straight up and
    /// forwards, in world units. Forwards is where the camera looks, so it climbs when the camera looks up.
    /// </summary>
    public void Fly(Vector3 move) => Pivot += Right * move.X + Vector3.UnitY * move.Y - Back * move.Z;

    /// <summary>Looks at a ball from far enough away to see all of it, without turning.</summary>
    public void Frame(Vector3 center, float radius)
    {
        Pivot = center;
        float fits = MathF.Max(radius, SmallestFramed) / MathF.Sin(FieldOfView / 2f) * FrameMargin;
        Distance = Math.Clamp(fits, MinDistance, MaxDistance);
    }
}
