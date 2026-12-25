using Super;

namespace SuperEditor.SceneView;

/// <summary>
/// The colours of the three axes: red for x, green for y and blue for z. They're the same wherever an axis shows, in the
/// grid, on the move handle and beside a number in the properties, so each is known at a glance.
/// </summary>
public static class AxisColors
{
    private static readonly Color[] Colors = [Color.Hex("#EB5454"), Color.Hex("#7CBF5A"), Color.Hex("#5485F2")];

    /// <summary>The colour of an axis by its number: 0 for x, 1 for y and 2 for z.</summary>
    public static Color Of(int axis) => Colors[axis];
}
