using System.Numerics;
using Super;

namespace SuperEditor.SceneView;

/// <summary>
/// The ground grid of the scene view: lines on the floor round the camera's pivot, a brighter one every tenth, and
/// the world's x and z axes in red and blue. The lines move apart tenfold as the camera backs away, so there are
/// never too many or too few to read distance from.
/// </summary>
public static class SceneGrid
{
    /// <summary>How many lines there are each way from the middle.</summary>
    public const int Reach = 50;

    private const int Major = 10;

    private static readonly Color MinorLine = new(1f, 1f, 1f, 0.07f);
    private static readonly Color MajorLine = new(1f, 1f, 1f, 0.16f);
    private static readonly Color AxisX = AxisColors.X with { A = 0.75f };
    private static readonly Color AxisZ = AxisColors.Z with { A = 0.75f };
    private static readonly DebugLook Look = new(Thickness: 1f);

    /// <summary>How far apart the lines are for a camera this far from its pivot: 1 from 3 units away, 10 from 30.</summary>
    public static float StepFor(float distance) => MathF.Pow(10f, MathF.Floor(MathF.Log10(MathF.Max(distance, 0.001f) / 3f)));

    public static void Draw(DebugCanvas debug, SceneCamera camera)
    {
        float step = StepFor(camera.Distance);
        float reach = Reach * step;

        // The middle keeps to the brighter lines, so those stay on round numbers as the pivot moves.
        float middleX = MathF.Round(camera.Pivot.X / (step * Major)) * step * Major;
        float middleZ = MathF.Round(camera.Pivot.Z / (step * Major)) * step * Major;
        for (int i = -Reach; i <= Reach; i++)
        {
            float x = middleX + i * step;
            float z = middleZ + i * step;
            debug.Line(new Vector3(x, 0f, middleZ - reach), new Vector3(x, 0f, middleZ + reach), Shade(x, step, i, AxisZ), Look);
            debug.Line(new Vector3(middleX - reach, 0f, z), new Vector3(middleX + reach, 0f, z), Shade(z, step, i, AxisX), Look);
        }
    }

    /// <summary>The colour of the line at this place across the grid: an axis where it's the world's zero.</summary>
    private static Color Shade(float across, float step, int index, Color axis)
    {
        if (MathF.Abs(across) < step * 0.5f)
        {
            return axis;
        }

        return index % Major == 0 ? MajorLine : MinorLine;
    }
}
