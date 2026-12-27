using System.Globalization;
using Super;

namespace SuperEditor.Forms;

/// <summary>A number that's being dragged: to the right it grows, faster with Shift and slower with Alt.</summary>
/// <param name="Shown">What the form shows that the number is in.</param>
/// <param name="Read">What a text means for this field.</param>
/// <param name="From">What the number was at the start.</param>
/// <param name="At">What it is by now, before it's rounded.</param>
internal sealed record NumberDrag(object Shown, FormField Field, Func<FormField, string, TypedValue> Read, double From, double At)
{
    /// <summary>How much a number changes for each pixel that it's dragged. One above 1 changes by its root times this.</summary>
    private const double Step = 0.03;
    private const double Faster = 4;
    private const double Slower = 0.25;

    /// <summary>The drag after the mouse's way in this tick.</summary>
    public NumberDrag Moved(Input input)
    {
        double step = Step * Math.Max(1, Math.Sqrt(Math.Abs(From))) * (input.Shift() ? Faster : 1) * (IsSlow(input) ? Slower : 1);
        return this with { At = NumberEditor.Kept(At + input.Mouse.Delta.X * step, Field.Schema) };
    }

    /// <summary>The number as it's written, with a digit more while it's dragged slowly.</summary>
    public string Text(Input input)
    {
        int digits = Field.Schema.IsOnly("integer") ? 0 : IsSlow(input) ? 3 : 2;
        return Math.Round(At, digits).ToString(CultureInfo.InvariantCulture);
    }

    private static bool IsSlow(Input input) => input.Down(Key.LeftAlt) || input.Down(Key.RightAlt);
}
