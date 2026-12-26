using System.Globalization;
using Super;
using Super.Ui;
using SuperEditor.SceneView;

namespace SuperEditor.Forms;

/// <summary>
/// A few numbers that belong together, such as a position, with a field for each axis. The file has them as one list, so
/// one that's typed is sent with the others. Its axis' letter can be dragged to the left and right to change it.
/// </summary>
internal sealed record VectorEditor(FormField Field, FieldEdits Edits) : UiView
{
    private const string Axes = "xyzw";
    private const float AxisWidth = 10f;

    /// <summary>How much lighter a letter is under the mouse, which says that it can be dragged.</summary>
    private const float Lightened = 0.35f;

    /// <summary>The id of the letter that a number is dragged by.</summary>
    public static string DragId(string path) => "drag:" + path;

    public static UiView Beside(FormField field, FieldEdits edits, FormLook look) =>
        Fits(field) && IsBeside(field, look) ? new VectorEditor(field, edits) : OwnFields.OverParts(field, edits, Fits(field));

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
                new Hoverable(over => new Text(name.ToUpperInvariant())
                    .FontSize(Environment.Theme.Small.FontSize)
                    .Weight(FontWeight.Medium)
                    .Foreground(over ? ink.Mix(Color.White, Lightened) : ink)
                    .Frame(width: AxisWidth, height: FieldLook.Height))
                    .Draggable(start => start.Button == MouseButton.Left ? Edits.Grab(number, Read) : null)
                    .Id(DragId(number.Path)),
                new FieldText(number, Edits, number.Set?.GetRawText() ?? "", Read) { Moves = true, Live = true },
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
