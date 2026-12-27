using System.Numerics;
using Super;

namespace SuperEditor.SceneView;

/// <summary>
/// How big a handle is in the world to be the same size on the screen from anywhere, and which way it's looked at. It
/// asks the camera, so it holds for one with perspective and for one without.
/// </summary>
public static class HandleSize
{
    /// <summary>
    /// How many units of the world an interface unit covers at a point, on a screen this many interface units tall, or
    /// null when the point is behind the camera or the screen has no height.
    /// </summary>
    public static float? UnitAt(in Camera camera, float screenHeight, Vector3 point)
    {
        float depth = Vector3.Dot(point - camera.Position, Vector3.Normalize(camera.Target - camera.Position));
        if (depth <= 0f || screenHeight <= 0f)
        {
            return null;
        }

        return (camera.IsOrthographic ? camera.Size : 2f * depth * MathF.Tan(camera.FieldOfView / 2f)) / screenHeight;
    }

    /// <summary>The way a camera looks at a point, one unit long. Without perspective that's the same for every point.</summary>
    public static Vector3 Sight(in Camera camera, Vector3 point) =>
        Vector3.Normalize((camera.IsOrthographic ? camera.Target : point) - camera.Position);

    /// <summary>The ways to the right, up and into the screen for a camera, each one unit long.</summary>
    internal static (Vector3 Right, Vector3 Up, Vector3 Forward) Axes(in Camera camera)
    {
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
        return (right, Vector3.Cross(right, forward), forward);
    }
}
