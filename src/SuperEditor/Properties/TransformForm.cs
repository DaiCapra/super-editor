using Super.Ui;
using SuperEditor.SceneView;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>An entity's transform as three rows, its position, rotation and scale, each with a field for x, y and z.</summary>
internal sealed record TransformForm(TransformEdits Edits, TransformValues Values) : UiView
{
    private const float LabelWidth = 48f;

    protected override UiView Build() => new VStack(HorizontalAlignment.Leading, 6f)
    {
        Row("Position", SceneTransform.Position),
        Row("Rotation", SceneTransform.Rotation),
        Row("Scale", SceneTransform.Scale),
    }
    .Id(Edits.Entered);

    private UiView Row(string label, string value)
    {
        var numbers = Values.Named(value);

        // A grid's columns are equal however long the numbers are, so the three rows line up.
        var fields = new Grid(TransformNumber.Axes.Length, 6f);
        for (int axis = 0; axis < TransformNumber.Axes.Length; axis++)
        {
            fields.Add(new TransformNumberField(Edits, new TransformNumber(value, axis), label, SceneTransform.Number(numbers[axis])));
        }

        return new HStack(VerticalAlignment.Center, 6f)
        {
            new Text(label).FontSize(12f).Foreground(Tone.Muted).LineLimit(1).Frame(width: LabelWidth, alignment: Alignment.Leading),
            fields.Frame(maxWidth: UiExtensions.Infinity),
        };
    }
}

/// <summary>One number of a transform: its axis and the field it's typed in.</summary>
/// <param name="Label">What the row is called, such as Position.</param>
/// <param name="Shown">The number as the file has it.</param>
internal sealed record TransformNumberField(TransformEdits Edits, TransformNumber Number, string Label, string Shown) : UiView
{
    private const float Height = 24f;
    private const float AxisWidth = 9f;

    /// <summary>The room before and after the number in its field.</summary>
    private const float Inset = 5f;

    /// <summary>How many characters always fit in a field.</summary>
    private const int Fits = 7;

    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var active = UseState(false);
        string axis = TransformNumber.Axes[Number.Axis].ToString().ToUpperInvariant();
        string text = Edits.Typed(Number) ?? Shown;

        // An empty field shows its prompt, which is then the number it goes back to when it's left that way. Escape
        // empties a field, so that's also how it gives up an edit.
        string prompt = text.Length > 0 ? $"{Label} {axis}" : Shown;
        var field = new TextField(prompt, text, typed => Edits.Type(Number, typed))
        {
            OnSubmit = typed => Edits.Enter(Number, typed),
            ClearsOnEscape = true,
        };

        // A text field shows the end of a text that's too long for it, and the end of 0.33333334 reads as another number.
        // So while nobody types in it, the start is drawn over it, with dots that say there's more.
        bool cut = !active.Value && text.Length > Fits;
        var ink = theme.Colors.Foreground;
        var start = new Text(cut ? text : "").FontSize(theme.Small.FontSize).Foreground(ink).LineLimit(1).Padding(Inset, 0f);

        return new HStack(VerticalAlignment.Center, 3f)
        {
            new Text(axis).FontSize(11f).Weight(FontWeight.SemiBold).Foreground(AxisColors.Of(Number.Axis)).Frame(width: AxisWidth),
            new LeavableField(field, active, () => Edits.Leave(Number))
                .Id(Number.Id)
                .Foreground(cut ? default : ink)
                .Overlay(start, Alignment.Leading),
        }
        .ControlSize(ControlSize.Small)

        // A text field takes three quarters of the padding controls have here, so this is what makes it leave that room.
        .Theme(theme with { Small = theme.Small with { Height = Height, Padding = Inset / 0.75f } });
    }
}
