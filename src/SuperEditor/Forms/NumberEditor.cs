using System.Globalization;
using System.Text.Json;
using Super.Ui;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>A number to type, with its unit after it, and a slider before it when it has a least and a most.</summary>
/// <param name="InCell">Whether it's in a table, which has no room for either.</param>
public sealed record NumberEditor(FormField Field, FieldEdits Edits, bool InCell) : UiView
{
    /// <summary>How wide the field is beside a slider.</summary>
    private const float BesideSlider = 48f;

    /// <summary>Whether what's typed waits until the field is left.</summary>
    public bool Waits { get; init; }

    /// <summary>The widest range a slider is any use for: past it, one pixel is many steps.</summary>
    private const double WidestSlider = 10_000;

    /// <summary>
    /// What a typed text is as this field's number, kept between its limits. Many keyboards have a comma on the number
    /// pad, so a comma is a decimal point in a text that has no other. An empty field that can be null is that.
    /// </summary>
    public static TypedValue Read(FormField field, string text)
    {
        string plain = text.Trim();
        if (plain.Length == 0)
        {
            return new TypedValue(field.Schema.AllowsNull ? "null" : null);
        }

        plain = plain.Contains('.') ? plain : plain.Replace(',', '.');
        if (!double.TryParse(plain, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || !double.IsFinite(number))
        {
            return new TypedValue(null, $"{text.Trim()} isn't a number.");
        }

        // A number the file has already is no edit, even one out of its limits, which only the game is to say.
        if (field.Value is { ValueKind: JsonValueKind.Number } now && now.GetDouble() == number)
        {
            return default;
        }

        bool whole = IsWhole(field.Schema);
        if (whole && number != Math.Truncate(number))
        {
            return new TypedValue(null, $"{text.Trim()} isn't a whole number.");
        }

        // Adding zero makes a zero of -0, which reads as a mistake.
        double kept = 0.0 + Kept(number, field.Schema);

        // Past what a double holds exactly, a whole number's own digits are what was meant.
        return new TypedValue(whole && kept == number && decimal.TryParse(plain, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal exact)
            ? exact.ToString("0", CultureInfo.InvariantCulture)
            : kept.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The same for a number that the game keeps as a float, which can't be as big.</summary>
    internal static TypedValue ReadFloat(FormField field, string text)
    {
        var typed = Read(field, text);
        return typed.Json is { } json && !float.IsFinite(float.Parse(json, NumberStyles.Float, CultureInfo.InvariantCulture))
            ? new TypedValue(null, $"{text.Trim()} is too big a number.")
            : typed;
    }

    /// <summary>A number kept between the limits of its field.</summary>
    internal static double Kept(double number, FieldSchema schema) =>
        Math.Min(Math.Max(number, schema.Minimum ?? number), schema.Maximum ?? number);

    /// <summary>Whether a number has a slider, which takes a least and a most that aren't too far apart.</summary>
    internal static bool HasSlider(FieldSchema schema) => schema is { Minimum: { } low, Maximum: { } high } && high > low && high - low <= WidestSlider;

    private static bool IsWhole(FieldSchema schema) => schema.IsOnly("integer");

    protected override UiView Build()
    {
        var input = new FieldText(Field, Edits, Field.IsNull ? "" : Field.Value!.Value.GetRawText(), Read) { Live = !Waits };
        var slider = !InCell && HasSlider(Field.Schema)
            ? Slider(Field.Schema.Minimum!.Value, Field.Schema.Maximum!.Value)
            : null;
        return new HStack(VerticalAlignment.Center, 6f)
        {
            slider,
            slider is null ? input.Frame(maxWidth: UiExtensions.Infinity) : input.Frame(width: BesideSlider),
            !InCell && Field.Schema.Unit is { } unit ? FieldLook.Line(unit).LayoutPriority(1f) : null,
        };
    }

    private UiView Slider(double low, double high)
    {
        // About a hundred steps from one end to the other, each a number that's short to write.
        int digits = IsWhole(Field.Schema) ? 0 : Math.Clamp(2 - (int)Math.Floor(Math.Log10(high - low)), 0, 6);
        string? typed = Use(() => Edits.Typed(Field.Path));
        double at = double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number
            : Field.Value is { ValueKind: JsonValueKind.Number } value ? value.GetDouble()
            : low;
        var slider = new Slider((float)at, to => Edits.Slide(Field, Rounded(to)), (float)low, (float)high)
        {
            Step = MathF.Pow(10f, -digits),
            Label = Field.Label,
        };
        return FieldLook.Small(slider.Frame(maxWidth: UiExtensions.Infinity), Environment.Theme).Id("slide:" + Field.Path);

        // A float has more digits than were meant, such as 0.30000001.
        string Rounded(float to) => Math.Clamp(Math.Round(to, digits), low, high).ToString(CultureInfo.InvariantCulture);
    }
}
