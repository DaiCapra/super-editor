using System.Globalization;
using Super.Ui;
using SuperEditor.SceneView;

namespace SuperEditor.Forms;

/// <summary>
/// A few numbers that belong together, such as a position, with a field for each axis. The file has them as one list, so
/// one that's typed is sent with the others.
/// </summary>
internal sealed record VectorEditor(FormField Field, FieldEdits Edits) : UiView
{
    private const string Axes = "xyzw";
    private const float AxisWidth = 9f;

    public static UiView Beside(FormField field, FieldEdits edits, FormLook look) =>
        Fits(field) && IsBeside(field, look) ? new VectorEditor(field, edits) : FieldEditors.OverParts(field, edits, Fits(field));

    public static UiView? Under(FormField field, FieldEdits edits, FormLook look) =>
        Fits(field) && !IsBeside(field, look) ? new VectorEditor(field, edits) : null;

    protected override UiView Build()
    {
        // A grid's columns are equal however long the numbers are, so the rows of several vectors line up.
        var fields = new Grid(Field.Schema.MinItems, 6f);
        for (int axis = 0; axis < Field.Schema.MinItems; axis++)
        {
            string name = Axes[axis].ToString();
            var number = Field.Item(axis, $"{Field.Path}.{name}", $"{Field.Label} {name.ToUpperInvariant()}");
            var ink = axis < 3 ? AxisColors.Of(axis) : Environment.Theme.Colors.MutedForeground;
            fields.Add(new HStack(VerticalAlignment.Center, 3f)
            {
                new Text(name.ToUpperInvariant()).FontSize(11f).Weight(FontWeight.SemiBold).Foreground(ink).Frame(width: AxisWidth),
                new FieldText(number, Edits, number.Set?.GetRawText() ?? "", Read) { Moves = true },
            });
        }

        return fields.Frame(maxWidth: UiExtensions.Infinity);
    }

    /// <summary>An item of a list has no label to leave room for.</summary>
    private static bool IsBeside(FormField field, FormLook look) => look.VectorsBeside || field.IsItem;

    /// <summary>Whether the value has as many numbers as it should. Anything else shows as the file has it.</summary>
    private static bool Fits(FormField field) => field.Count == field.Schema.MinItems;

    /// <summary>A number the game can read, which keeps these as floats.</summary>
    private static TypedValue Read(FormField field, string text)
    {
        var typed = NumberEditor.Read(field, text);
        return typed.Json is { } json && !float.IsFinite(float.Parse(json, NumberStyles.Float, CultureInfo.InvariantCulture))
            ? new TypedValue(null, $"{text.Trim()} is too big a number.")
            : typed;
    }
}
