using System.Globalization;
using System.Text.Json;
using Super;
using Super.Ui;
using SuperEditor.Checking;
using SuperEditor.Files;
using SuperEditor.Properties;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>How a form is laid out.</summary>
/// <param name="LabelWidth">The room for the labels, so the controls start at the same place.</param>
/// <param name="VectorsBeside">Whether a vector's numbers fit beside its label. They go under it otherwise.</param>
public sealed record FormLook(float LabelWidth, bool VectorsBeside)
{
    /// <summary>Whether it's the cell of a table, which has room for the value and nothing beside it.</summary>
    public bool InCell { get; init; }

    /// <summary>For fields of any name.</summary>
    public static FormLook Wide { get; } = new(92f, VectorsBeside: false);

    /// <summary>For fields whose names are short, such as a transform's.</summary>
    public static FormLook Narrow { get; } = new(48f, VectorsBeside: true);
}

/// <summary>What one kind of field is edited with. The form knows them only by this.</summary>
/// <param name="Edits">Whether it can edit every value a field like this can have.</param>
/// <param name="Of">The control for a field, beside its label. It sends what a person does with it to the edits.</param>
internal sealed record FieldEditor(Func<FieldSchema, bool> Edits, Func<FormField, FieldEdits, FormLook, UiView> Of)
{
    /// <summary>What goes under the label, as wide as the form, or null for a field that's all on one line.</summary>
    public Func<FormField, FieldEdits, FormLook, UiView?> Under { get; init; } = (_, _, _) => null;

    /// <summary>
    /// Whether the value is one on a line of its own. The control can then show that several things differ and set one
    /// value for them all, and it fits in the cell of a table.
    /// </summary>
    public bool IsOneValue { get; init; } = true;

    /// <summary>
    /// Whether what's under the label starts folded, as it's of something else. The control stays as it is either way.
    /// </summary>
    public bool StartsFolded { get; init; }

    /// <summary>Whether a control for more than one value shows any, which is quieter for a default. A button that adds one isn't.</summary>
    public Func<FormField, bool> ShowsValue { get; init; } = field => !field.IsNull;
}

/// <summary>Every field editor there is. The first that can edit a field does.</summary>
internal static class FieldEditors
{
    private static readonly FieldEditor[] All =
    [
        new(schema => schema.Choices.Count > 0 || (schema.IsOnly("boolean") && schema.AllowsNull), (field, edits, _) => new ChoiceEditor(field, edits)),
        new(schema => schema.IsOnly("boolean"), (field, edits, _) => Toggle(field, edits)),
        new(schema => schema.IsOnly("integer", "number"), (field, edits, look) => new NumberEditor(field, edits, look.InCell)),
        new(schema => schema.NamesSomething, (field, edits, _) => new NameEditor(field, edits))
        {
            Under = (field, edits, look) => edits.Referred(field) is { } record ? new ReferredForm(edits, field, record, look) : null,
            StartsFolded = true,
        },
        new(schema => schema.IsOnly("string"), (field, edits, _) => Text(field, edits)),
        new(schema => schema.IsVector, VectorEditor.Beside) { Under = VectorEditor.Under, IsOneValue = false },
        new(ListEditor.Edits, ListEditor.Beside) { Under = ListEditor.Under, IsOneValue = false, ShowsValue = field => field.Count > 0 },
        new(DictionaryEditor.Edits, DictionaryEditor.Beside) { Under = DictionaryEditor.Under, IsOneValue = false, ShowsValue = field => field.Count > 0 },

        // An object with fields of its own, which are a form inside the form.
        new(schema => schema.IsOnly("object") && schema.Names.Count > 0, (field, edits, _) => OverParts(field, edits, field.Value is { ValueKind: JsonValueKind.Object }))
        {
            Under = (field, edits, look) => field.Value is { ValueKind: JsonValueKind.Object } values ? new FieldForm(edits, field.Schema, values, look, field) : null,
            IsOneValue = false,
        },
    ];

    /// <summary>The editor for a field, or null when there's none and the form can only show it.</summary>
    public static FieldEditor? For(FieldSchema schema) => All.FirstOrDefault(editor => editor.Edits(schema));

    /// <summary>Text to type.</summary>
    public static UiView Text(FormField field, FieldEdits edits) => new FieldText(
        field,
        edits,
        field.IsNull ? "" : JsonValues.TextOf(field.Value) ?? JsonValues.OneLine(field.Value!.Value),
        ReadText);

    /// <summary>
    /// What's beside the label of a field whose parts are under it, which is nothing. One that isn't there can be
    /// added, and a value with other parts than the field has shows as the file has it.
    /// </summary>
    public static UiView OverParts(FormField field, FieldEdits edits, bool fits) =>
        field.IsNull ? AddButton.For(field, edits)
        : fits ? new Spacer()
        : FieldLook.Value(field.Value);

    /// <summary>What a typed text is in JSON. An empty one is null in a field that can be that.</summary>
    private static TypedValue ReadText(FormField field, string text) => new(text.Length == 0 && field.Schema.AllowsNull ? "null" : JsonValues.Text(text));

    /// <summary>On or off.</summary>
    private static UiView Toggle(FormField field, FieldEdits edits)
    {
        var toggle = new Toggle("", field.Value is { ValueKind: JsonValueKind.True }, on => edits.Set(field, on ? "true" : "false"))
            .Id(FieldLook.Id(field.Path));
        return field.Mixed ? new HStack(VerticalAlignment.Center, 6f) { toggle, FieldLook.Line(FieldLook.Differs) } : toggle;
    }
}

/// <summary>What the controls of the form look like, written down once so that they stay alike.</summary>
internal static class FieldLook
{
    public const float Height = 24f;

    /// <summary>What a field that's null reads.</summary>
    public const string None = "None";

    /// <summary>What a field reads that's of several things with different values.</summary>
    public const string Differs = "Mixed";

    /// <summary>The room before and after the text in a field.</summary>
    public const float Inset = 6f;

    private const float TipWidth = 260f;

    /// <summary>How much of a text is laid out. No more than this fits on a line, and a value can be a whole level.</summary>
    private const int LongestLine = 100;

    /// <summary>The id of a field's row.</summary>
    public static string RowId(string path) => "field:" + path;

    /// <summary>The id of the control for a field.</summary>
    public static string Id(string path) => "edit:" + path;

    /// <summary>A quiet text on one line, with dots when there's more.</summary>
    public static UiView Line(string text) => EditorLook.Note(text.Length > LongestLine ? text[..LongestLine] : text).LineLimit(1);

    /// <summary>A value on one line, or a word for none.</summary>
    public static UiView Value(JsonElement? value) => Line(value is null or { ValueKind: JsonValueKind.Null } ? None : JsonValues.OneLine(value.Value));

    /// <summary>What's wrong with a field, under it, or null when nothing is.</summary>
    public static UiView? Refused(string? problem, string path, ThemeColors colors) =>
        problem is null ? null : new Text(problem).FontSize(12f).Foreground(colors.Destructive).Id("refused:" + path);

    /// <summary>What's wrong with a button beside it that fixes it, or alone when no command is known to.</summary>
    public static UiView? Fixable(UiView? problem, string id, string? fix, FieldEdits edits) => problem is null || fix is null ? problem : new HStack(VerticalAlignment.Top, 6f)
    {
        problem.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
        new FixButton(id, fix, () => edits.Fix(fix)),
    };

    /// <summary>A label with what the schema says about its field as a tooltip, when that's anything.</summary>
    public static UiView Explained(UiView label, FormField field, ThemeColors colors) =>
        field.About is { } about ? label.Tooltip(EditorLook.Tip(about, colors, TipWidth)) : label;

    /// <summary>The size of the controls in the form, which is smaller than anywhere else.</summary>
    public static UiView Small(UiView control, Theme theme) => control.SmallControls(theme, Height, inset: Inset);
}

/// <summary>A value from a list, such as an enum's, or a yes or no that can also be neither.</summary>
internal sealed record ChoiceEditor(FormField Field, FieldEdits Edits) : UiView
{
    /// <summary>What stands for a value that isn't there, which no JSON is.</summary>
    private const string Missing = "";

    protected override UiView Build()
    {
        List<PickerOption<string>> options = Field.Schema.Choices is { Count: > 0 } choices
            ? [.. choices.Select(choice => new PickerOption<string>(Label(choice), choice.GetRawText()))]
            : [new(FieldLook.None, "null"), new("Yes", "true"), new("No", "false")];
        string now = Field.Value is { } value
            ? options.FirstOrDefault(option => JsonValues.Same(option.Value, value.GetRawText()))?.Value ?? value.GetRawText()
            : Missing;

        // A value that isn't on the list shows as the file has it, and can be changed for one that is.
        if (options.All(option => option.Value != now))
        {
            options.Insert(0, new PickerOption<string>(Field.Mixed ? FieldLook.Differs : now == Missing ? "Not set" : Label(Field.Value!.Value), now));
        }

        var picker = new Picker<string>(Field.Label, now, options, Pick) { Style = PickerStyle.Menu };
        return FieldLook.Small(picker.Id(FieldLook.Id(Field.Path)), Environment.Theme);
    }

    private void Pick(string json)
    {
        if (json != Missing)
        {
            Edits.Set(Field, json);
        }
    }

    private static string Label(JsonElement value) => value.ValueKind == JsonValueKind.Null
        ? FieldLook.None
        : JsonValues.TextOf(value) ?? JsonValues.OneLine(value);
}

/// <summary>A number to type, with its unit after it, and a slider before it when it has a least and a most.</summary>
/// <param name="InCell">Whether it's in a table, which has no room for either.</param>
public sealed record NumberEditor(FormField Field, FieldEdits Edits, bool InCell) : UiView
{
    /// <summary>How wide the field is beside a slider.</summary>
    private const float BesideSlider = 48f;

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
        double kept = 0.0 + Math.Min(Math.Max(number, field.Schema.Minimum ?? number), field.Schema.Maximum ?? number);

        // Past what a double holds exactly, a whole number's own digits are what was meant.
        return new TypedValue(whole && kept == number && decimal.TryParse(plain, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal exact)
            ? exact.ToString("0", CultureInfo.InvariantCulture)
            : kept.ToString(CultureInfo.InvariantCulture));
    }

    private static bool IsWhole(FieldSchema schema) => schema.IsOnly("integer");

    protected override UiView Build()
    {
        var input = new FieldText(Field, Edits, Field.IsNull ? "" : Field.Value!.Value.GetRawText(), Read);
        var slider = !InCell && Field.Schema is { Minimum: { } low, Maximum: { } high } && high > low && high - low <= WidestSlider
            ? Slider(low, high)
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

/// <summary>A line to type a field's value in.</summary>
/// <param name="Shown">The value as text, which shows while nothing is typed.</param>
/// <param name="Read">What a typed text means.</param>
internal sealed record FieldText(FormField Field, FieldEdits Edits, string Shown, Func<FormField, string, TypedValue> Read) : UiView
{
    /// <summary>
    /// Whether Up and Down go to the field above and below, as in a block of numbers. The keys are then the field's
    /// alone, so it's emptied by Escape and shows faintly what it goes back to, which only suits one that can't be empty.
    /// </summary>
    public bool Moves { get; init; }

    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var active = UseState(false);
        string text = Use(() => Edits.Typed(Field.Path)) ?? Shown;

        // A field that was just added has the keyboard from when it shows until Enter. That's asked once, as another view
        // would lose it.
        int entered = Use(() => Edits.Entered(Field.Path));
        bool wanted = UseState(Edits.Wants(Field.Path) ? entered : (int?)null).Value == entered;
        string prompt = Moves ? (text.Length > 0 ? Field.Label : Shown) : Field.Mixed ? FieldLook.Differs : Field.Schema.AllowsNull ? FieldLook.None : "";
        var field = new TextField(prompt, text, typed => Edits.Type(Field, typed, Read))
        {
            OnSubmit = typed => Edits.Enter(Field, typed, Read),

            // So that Escape gets to the editor, which gives up the edit.
            SharesKeys = !Moves,
            ClearsOnEscape = Moves,
        };

        // A text field shows the end of a text that's too long for it. While nobody types in it the start is drawn over
        // it, with dots when there's more.
        bool rests = !active.Value && text.Length > 0;
        var ink = theme.Colors.Foreground;
        var start = new Text(rests ? text : "").FontSize(theme.Small.FontSize).Foreground(ink).LineLimit(1).Padding(FieldLook.Inset, 0f);
        var input = new LeavableField(field, active, () => Edits.Leave(Field)) { OnTake = keyboard => Edits.Take(Field, shares: !Moves, keyboard) }
            .Id(FieldLook.Id(Field.Path));
        var line = (wanted ? input.DefaultFocus() : input)
            .Foreground(rests ? default : ink)
            .Overlay(start, Alignment.Leading);
        return FieldLook.Small(line, theme).Id(entered);
    }
}
