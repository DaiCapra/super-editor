using System.Globalization;
using System.Text.Json;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Properties;

namespace SuperEditor.Records;

/// <summary>What one kind of field is edited with. The form knows them only by this.</summary>
public interface IFieldEditor
{
    /// <summary>Whether it can edit every value a field like this can have.</summary>
    bool Edits(FieldSchema schema);

    /// <summary>The control for a field. It sends what a person does with it to <paramref name="edits"/>.</summary>
    UiView Of(FormField field, RecordEdits edits);
}

/// <summary>Every field editor there is. The first that can edit a field does.</summary>
internal static class FieldEditors
{
    public static IReadOnlyList<IFieldEditor> All { get; } = [new ChoiceEditor(), new ToggleEditor(), new NumberEditor(), new TextEditor()];

    /// <summary>The editor for a field, or null when there's none and the form can only show it.</summary>
    public static IFieldEditor? For(FieldSchema schema) => All.FirstOrDefault(editor => editor.Edits(schema));
}

/// <summary>What the controls of the form look like, written down once so that they stay alike.</summary>
internal static class FieldLook
{
    public const float Height = 24f;

    /// <summary>What a field that's null reads.</summary>
    public const string None = "None";

    /// <summary>The room before and after the text in a field.</summary>
    public const float Inset = 6f;

    /// <summary>The id of the control for a field.</summary>
    public static string Id(string path) => "edit:" + path;

    public static string? Number(double? number) => number?.ToString(CultureInfo.InvariantCulture);

    /// <summary>The size of the controls in the form, which is smaller than anywhere else.</summary>
    public static UiView Small(UiView control, Theme theme) => control
        .ControlSize(ControlSize.Small)

        // A text field takes three quarters of the padding controls have here, so this is what makes it leave that room.
        .Theme(theme with { Small = theme.Small with { Height = Height, Padding = Inset / 0.75f } });
}

/// <summary>A value from a list, such as an enum's, or a yes or no that can also be neither.</summary>
internal sealed class ChoiceEditor : IFieldEditor
{
    public bool Edits(FieldSchema schema) => schema.Choices.Count > 0 || (schema.IsOnly("boolean") && schema.AllowsNull);

    public UiView Of(FormField field, RecordEdits edits) => new ChoiceControl(field, edits);

    private sealed record ChoiceControl(FormField Field, RecordEdits Edits) : UiView
    {
        /// <summary>What stands for a value that isn't there, which no JSON is.</summary>
        private const string Missing = "";

        protected override UiView Build()
        {
            var options = Options();
            string now = Field.Value is { } value
                ? options.FirstOrDefault(option => JsonValues.Same(option.Value, value.GetRawText()))?.Value ?? value.GetRawText()
                : Missing;

            // A value that isn't on the list shows as the file has it, and can be changed for one that is.
            if (options.All(option => option.Value != now))
            {
                options.Insert(0, new PickerOption<string>(now == Missing ? "Not set" : Label(Field.Value!.Value), now));
            }

            var picker = new Picker<string>(Field.Label, now, options, Pick) { Style = PickerStyle.Menu };
            return FieldLook.Small(picker.Id(FieldLook.Id(Field.Path)), Environment.Theme);
        }

        private List<PickerOption<string>> Options() => Field.Schema.Choices is { Count: > 0 } choices
            ? [.. choices.Select(choice => new PickerOption<string>(Label(choice), choice.GetRawText()))]
            : [new(FieldLook.None, "null"), new("Yes", "true"), new("No", "false")];

        private void Pick(string json)
        {
            if (json != Missing)
            {
                Edits.Set(Field, json);
            }
        }

        private static string Label(JsonElement value) => value.ValueKind == JsonValueKind.Null
            ? FieldLook.None
            : JsonValues.TextOf(value.GetRawText()) ?? JsonValues.OneLine(value);
    }
}

/// <summary>On or off.</summary>
internal sealed class ToggleEditor : IFieldEditor
{
    public bool Edits(FieldSchema schema) => schema.IsOnly("boolean") && !schema.AllowsNull;

    public UiView Of(FormField field, RecordEdits edits) =>
        new Toggle("", field.Value is { ValueKind: JsonValueKind.True }, on => edits.Set(field, on ? "true" : "false"))
            .Id(FieldLook.Id(field.Path));
}

/// <summary>A number to type, with its unit after it, and a slider before it when it has a least and a most.</summary>
public sealed class NumberEditor : IFieldEditor
{
    /// <summary>How wide the field is beside a slider.</summary>
    private const float BesideSlider = 48f;

    /// <summary>The widest range a slider is any use for: past it, one pixel is many steps.</summary>
    private const double WidestSlider = 10_000;

    public bool Edits(FieldSchema schema) => schema.IsOnly("integer", "number");

    public UiView Of(FormField field, RecordEdits edits) => new NumberControl(field, edits);

    /// <summary>
    /// What a typed text is as this field's number, kept between its limits. Many keyboards have a comma on the number
    /// pad, so a comma is a decimal point in a text that has no other. An empty field that can be null is that.
    /// </summary>
    public static TypedValue Read(FormField field, string text)
    {
        string plain = text.Trim();
        if (plain.Length == 0)
        {
            return new TypedValue(field.AllowsNull ? "null" : null);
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

        double kept = Math.Min(Math.Max(number, field.Schema.Minimum ?? number), field.Schema.Maximum ?? number);

        // Past what a double holds exactly, a whole number's own digits are what was meant.
        bool exact = whole && kept == number && decimal.TryParse(plain, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
        return new TypedValue(exact
            ? decimal.Parse(plain, NumberStyles.Float, CultureInfo.InvariantCulture).ToString("0", CultureInfo.InvariantCulture)
            : kept.ToString(CultureInfo.InvariantCulture));
    }

    private static bool IsWhole(FieldSchema schema) => schema.IsOnly("integer");

    private sealed record NumberControl(FormField Field, RecordEdits Edits) : UiView
    {
        protected override UiView Build()
        {
            string shown = Field.IsNull ? "" : Field.Value!.Value.GetRawText();
            var input = new FieldText(Field, Edits, shown, Read);
            bool slides = Field.Schema is { Minimum: { } low, Maximum: { } high } && high > low && high - low <= WidestSlider;
            var row = new HStack(VerticalAlignment.Center, 6f)
            {
                slides ? Slider(Field.Schema.Minimum!.Value, Field.Schema.Maximum!.Value) : null,
                slides ? input.Frame(width: BesideSlider) : input.Frame(maxWidth: UiExtensions.Infinity),
            };
            if (Field.Schema.Unit is { } unit)
            {
                row.Add(new Text(unit).FontSize(12f).Foreground(Tone.Muted).LineLimit(1).LayoutPriority(1f));
            }

            return FieldLook.Small(row, Environment.Theme);
        }

        private UiView Slider(double low, double high)
        {
            // About a hundred steps from one end to the other, each a number that's short to write.
            int digits = IsWhole(Field.Schema) ? 0 : Math.Clamp(2 - (int)Math.Floor(Math.Log10(high - low)), 0, 6);
            string? typed = Use(() => Edits.Typed(Field.Path));
            double at = double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number
                : Field.Value is { ValueKind: JsonValueKind.Number } value ? value.GetDouble()
                : low;
            return new Slider((float)at, to => Edits.Slide(Field, Rounded(to)), (float)low, (float)high)
            {
                Step = MathF.Pow(10f, -digits),
                Label = Field.Label,
            }
            .Frame(maxWidth: UiExtensions.Infinity)
            .Id("slide:" + Field.Path);

            // A float has more digits than were meant, such as 0.30000001.
            string Rounded(float to) => Math.Clamp(Math.Round(to, digits), low, high).ToString(CultureInfo.InvariantCulture);
        }
    }
}

/// <summary>Text to type. It's also what a reference to a model or a record is typed in, until those have pickers.</summary>
internal sealed class TextEditor : IFieldEditor
{
    public bool Edits(FieldSchema schema) => schema.IsOnly("string");

    public UiView Of(FormField field, RecordEdits edits) => new TextControl(field, edits);

    /// <summary>What a typed text is in JSON. An empty one is null in a field that can be that.</summary>
    internal static TypedValue Read(FormField field, string text) => new(text.Length == 0 && field.AllowsNull ? "null" : JsonValues.Text(text));

    private sealed record TextControl(FormField Field, RecordEdits Edits) : UiView
    {
        protected override UiView Build()
        {
            string shown = Field.IsNull ? "" : JsonValues.TextOf(Field.Value!.Value.GetRawText()) ?? JsonValues.OneLine(Field.Value!.Value);
            return FieldLook.Small(new FieldText(Field, Edits, shown, Read), Environment.Theme);
        }
    }
}

/// <summary>A line to type a field's value in.</summary>
/// <param name="Shown">The value as text, which shows while nothing is typed.</param>
/// <param name="Read">What a typed text means.</param>
internal sealed record FieldText(FormField Field, RecordEdits Edits, string Shown, Func<FormField, string, TypedValue> Read) : UiView
{
    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var active = UseState(false);
        string text = Use(() => Edits.Typed(Field.Path)) ?? Shown;
        var field = new TextField(Field.AllowsNull ? FieldLook.None : "", text, typed => Edits.Type(Field, typed, Read))
        {
            OnSubmit = typed => Edits.Enter(Field, typed, Read),

            // So that Escape gets to RecordKeys, which gives up the edit.
            SharesKeys = true,
        };

        // A text field shows the end of a text that's too long for it. While nobody types in it the start is drawn over
        // it, with dots when there's more.
        bool rests = !active.Value && text.Length > 0;
        var ink = theme.Colors.Foreground;
        var start = new Text(rests ? text : "").FontSize(theme.Small.FontSize).Foreground(ink).LineLimit(1).Padding(FieldLook.Inset, 0f);
        return new LeavableField(field, active, () => Edits.Leave(Field)) { OnTake = () => Edits.Take(Field) }
            .Id(FieldLook.Id(Field.Path))
            .Foreground(rests ? default : ink)
            .Overlay(start, Alignment.Leading)
            .Id(Use(() => Edits.Entered(Field.Path)));
    }
}
