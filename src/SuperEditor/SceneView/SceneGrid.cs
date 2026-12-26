using System.Numerics;
using Super;

namespace SuperEditor.SceneView;

/// <summary>
/// The ground grid of the scene view: lines on the floor round the camera's pivot, a brighter one every tenth, and
/// the world's x and z axes in red and blue. The lines move apart tenfold as the camera backs away, so there are
/// never too many or too few to read distance from. A view straight along the ground would only see its edge, so there
/// it's drawn on the plane through the world's middle that the view faces.
/// </summary>
public static class SceneGrid
{
    /// <summary>How many lines there are each way from the middle.</summary>
    public const int Reach = 50;

    private const int Major = 10;

    private static readonly Color MinorLine = new(1f, 1f, 1f, 0.07f);
    private static readonly Color MajorLine = new(1f, 1f, 1f, 0.16f);
    private static readonly DebugLook Look = new(Thickness: 1f);

    /// <summary>How far apart the lines are for a camera this far from its pivot: 1 from 3 units away, 10 from 30.</summary>
    public static float StepFor(float distance) => MathF.Pow(10f, MathF.Floor(MathF.Log10(MathF.Max(distance, 0.001f) / 3f)));

    public static void Draw(DebugCanvas debug, SceneCamera camera)
    {
        float step = StepFor(camera.Distance);
        float reach = Reach * step;

        // The two axes that lie in the plane it's drawn on.
        int facing = CameraViews.AxisOf(camera.View);
        int one = (facing + 1) % 3;
        int other = (facing + 2) % 3;
        Lines(one, other);
        Lines(other, one);

        // The lines along one of the axes, side by side across the other.
        void Lines(int along, int across)
        {
            float middle = Middle(across);
            var from = Vector3.Zero.WithElement(along, Middle(along) - reach);
            var to = Vector3.Zero.WithElement(along, Middle(along) + reach);
            var axis = AxisColors.Of(along) with { A = 0.75f };
            for (int i = -Reach; i <= Reach; i++)
            {
                float at = middle + i * step;
                debug.Line(from.WithElement(across, at), to.WithElement(across, at), Shade(at, step, i, axis), Look);
            }
        }

        // The middle keeps to the brighter lines, so those stay on round numbers as the pivot moves.
        float Middle(int axis) => MathF.Round(camera.Pivot[axis] / (step * Major)) * step * Major;
    }

    /// <summary>The colour of the line at this place across the grid: an axis where it's the world's zero.</summary>
    private static Color Shade(float across, float step, int index, Color axis) =>
        MathF.Abs(across) < step * 0.5f ? axis
        : index % Major == 0 ? MajorLine
        : MinorLine;
}
