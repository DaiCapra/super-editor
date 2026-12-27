using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;

namespace SuperEditor.Live;

/// <summary>
/// What the values of the running game's components can be changed to. The game says no more of its fields than their
/// values, so what each can be is told from those: a number stays one, and which numbers will do is for the game to say.
/// </summary>
internal sealed class LiveSchemas
{
    /// <summary>The schemas by their text, so that the fields of a component stay the same ones while its values change.</summary>
    private readonly Dictionary<string, FieldSchema> _schemas = new(StringComparer.Ordinal);

    /// <summary>The schema that goes with a value.</summary>
    public FieldSchema Of(JsonElement value)
    {
        string text = SchemaOf(value);
        if (!_schemas.TryGetValue(text, out var schema))
        {
            _schemas[text] = schema = FieldSchema.Read(text);
        }

        return schema;
    }

    /// <summary>What a value can be changed to, going by what it is. One that says nothing, such as null, can't be edited.</summary>
    private static string SchemaOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => """{"type":"number"}""",
        JsonValueKind.True or JsonValueKind.False => """{"type":"boolean"}""",
        JsonValueKind.String when !IsStandIn(value.GetString()!) => """{"type":"string"}""",
        JsonValueKind.Array => ListSchema([.. value.EnumerateArray()]),
        JsonValueKind.Object => ObjectSchema([.. value.EnumerateObject()]),
        _ => "{}",
    };

    private static string ObjectSchema(IReadOnlyList<JsonProperty> fields) =>
        $$"""{"type":"object","properties":{{{string.Join(',', fields.Select(field => $"{JsonValues.Text(field.Name)}:{SchemaOf(field.Value)}"))}}},"required":[{{string.Join(',', fields.Select(field => JsonValues.Text(field.Name)))}}]}""";

    /// <summary>Two to four numbers are taken for ones that belong together, such as a position or a color. A list of several kinds of things can't be edited.</summary>
    private static string ListSchema(IReadOnlyList<JsonElement> items)
    {
        string[] kinds = [.. items.Select(SchemaOf).Distinct()];
        string size = kinds is ["""{"type":"number"}"""] && items.Count is >= 2 and <= 4 ? $",\"minItems\":{items.Count},\"maxItems\":{items.Count}" : "";
        return kinds is [var kind] ? $$"""{"type":"array","items":{{kind}}{{size}}}""" : "{}";
    }

    /// <summary>Whether a text stands for something the game can't write out, such as <c>&lt;Inventory&gt;</c>.</summary>
    private static bool IsStandIn(string text) => text is ['<', .., '>'];
}
