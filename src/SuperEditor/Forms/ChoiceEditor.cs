using System.Text.Json;
using Super.Ui;
using SuperEditor.Fields;
using SuperEditor.Files;

namespace SuperEditor.Forms;

/// <summary>A value from a list, such as an enum's, or a yes or no that can also be neither.</summary>
internal sealed record ChoiceEditor(IField Field) : UiView
{
    /// <summary>What stands for a value that isn't there, which no JSON is.</summary>
    private const string Missing = "";

    /// <summary>The only values a field can have, or none when it isn't one of a list.</summary>
    public static IReadOnlyList<JsonElement> Choices(IFieldSchema schema) =>
        schema.Says("enum") is { ValueKind: JsonValueKind.Array } choices ? [.. choices.EnumerateArray()] : [];

    protected override UiView Build()
    {
        List<PickerOption<string>> options = Choices(Field.Schema) is { Count: > 0 } choices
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
        return FieldLook.Small(picker.Id(Field.Id), Environment.Theme);
    }

    private void Pick(string json)
    {
        if (json != Missing)
        {
            Field.Set(json);
        }
    }

    private static string Label(JsonElement value) => value.ValueKind == JsonValueKind.Null
        ? FieldLook.None
        : JsonValues.TextOf(value) ?? JsonValues.OneLine(value);
}
