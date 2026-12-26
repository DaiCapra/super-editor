using System.Numerics;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// The places an entity is snapped to: every whole number of steps along each axis its position is counted in, in the
/// numbers of its file. For an entity under another one, that's its parent's axes and not the world's.
/// </summary>
public static class SnapGrid
{
    /// <summary>How many digits after the point a position is written with, so a file doesn't fill with long tails.</summary>
    private const int Digits = 3;

    /// <summary>
    /// How far apart the places are in these settings. A step that isn't a positive number makes no grid, so the usual
    /// one counts instead.
    /// </summary>
    public static float StepOf(EditorSettings settings) =>
        float.IsFinite(settings.SnapStep) && settings.SnapStep > 0f ? settings.SnapStep : new EditorSettings().SnapStep;

    /// <summary>A number as a position is written.</summary>
    public static float Rounded(float number) => (float)Math.Round(number, Digits);

    /// <summary>The place nearest to a position.</summary>
    public static Vector3 Nearest(Vector3 position, float step) =>
        new(Nearest(position.X, step), Nearest(position.Y, step), Nearest(position.Z, step));

    /// <summary>The whole number of steps nearest to a number.</summary>
    private static float Nearest(float number, float step) => Rounded(MathF.Round(number / step) * step);
}
