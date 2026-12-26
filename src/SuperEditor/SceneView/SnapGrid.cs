using System.Numerics;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// The places an entity is snapped to: every whole number of steps along each axis its position is counted in, in the
/// numbers of its file. For an entity under another one, that's its parent's axes and not the world's. It also has the
/// steps that turning and scaling snap by, and how numbers that a drag comes to are written.
/// </summary>
public static class SnapGrid
{
    /// <summary>How many digits after the point a position is written with, so a file doesn't fill with long tails.</summary>
    private const int Digits = 3;

    /// <summary>The most digits a number is written with, which is about what it's kept with.</summary>
    private const int MostDigits = 6;

    /// <summary>The smallest step from one written position to the next.</summary>
    internal const float Smallest = 0.001f;

    /// <summary>
    /// How far apart the places are in these settings. A step that isn't a positive number makes no grid, so the usual
    /// one counts instead.
    /// </summary>
    public static float StepOf(EditorSettings settings) => StepOf(settings, HandleTool.Move);

    /// <summary>
    /// How much at a time a handle changes the number it's for: units for a position, degrees for a rotation and times its
    /// size for a scale.
    /// </summary>
    public static float StepOf(EditorSettings settings, HandleTool tool)
    {
        float step = Of(settings);
        return float.IsFinite(step) && step > 0f ? step : Of(new EditorSettings());

        float Of(EditorSettings from) => tool switch
        {
            HandleTool.Rotate => from.SnapAngle,
            HandleTool.Scale => from.SnapScale,
            _ => from.SnapStep,
        };
    }

    /// <summary>Sets how much at a time a handle changes the number it's for.</summary>
    public static void SetStep(EditorSettings settings, HandleTool tool, float step)
    {
        switch (tool)
        {
            case HandleTool.Rotate:
                settings.SnapAngle = step;
                break;
            case HandleTool.Scale:
                settings.SnapScale = step;
                break;
            default:
                settings.SnapStep = step;
                break;
        }
    }

    /// <summary>A number as a position is written.</summary>
    public static float Rounded(float number) => (float)Math.Round(number, Digits);

    /// <summary>
    /// A number as a position is written under a parent that makes one of it this long in the world. Under a big one it has
    /// more digits, as each is further.
    /// </summary>
    public static float Rounded(float number, float unit) =>
        (float)Math.Round(number, unit < 10f ? Digits : Math.Min(Digits + (int)MathF.Log10(unit), MostDigits));

    /// <summary>A number as a scale is written. A small one has more digits, so that it still grows smoothly.</summary>
    public static float RoundedScale(float number)
    {
        float size = MathF.Abs(number);
        return (float)Math.Round(number, size is >= 1f or 0f ? Digits : Math.Min(Digits + (int)-MathF.Log10(size), MostDigits));
    }

    /// <summary>The place nearest to a position.</summary>
    public static Vector3 Nearest(Vector3 position, float step) =>
        new(Nearest(position.X, step), Nearest(position.Y, step), Nearest(position.Z, step));

    /// <summary>The whole number of steps nearest to a number.</summary>
    public static float Nearest(float number, float step) => Rounded(MathF.Round(number / step) * step);
}
