using System.Globalization;
using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>What a value starts as when a person adds it: the least that its schema takes.</summary>
internal static class FieldStart
{
    /// <summary>How deep values are filled in. A type that has to hold itself has no end.</summary>
    private const int Deepest = 8;

    /// <summary>
    /// A first value that isn't null, or null when only a person can say, as for the name of a model. In an object, a
    /// field like that is left out, and the form then says that it's missing.
    /// </summary>
    public static string? Of(FieldSchema schema) => Of(schema, 0);

    /// <summary>The fields an object has to have, each with a first value: null when it can be that, and otherwise as above.</summary>
    public static IEnumerable<(string Name, string? Json)> Required(FieldSchema schema, int depth = 0) =>
        from name in schema.Names.Where(schema.Requires)
        let field = schema.Field(name)!
        select (name, field.AllowsNull ? "null" : Of(field, depth));

    private static string? Of(FieldSchema schema, int depth)
    {
        if (depth > Deepest || schema.NamesSomething)
        {
            return null;
        }

        if (schema.Choices.Where(choice => choice.ValueKind != JsonValueKind.Null).Select(JsonValues.Spaced).FirstOrDefault() is { } first)
        {
            return first;
        }

        return schema switch
        {
            _ when schema.IsOnly("boolean") => "false",
            _ when schema.IsOnly("integer", "number") => Number(schema),
            _ when schema.IsOnly("string") => "\"\"",
            { Items: { } items } => List(items, schema.MinItems, depth),
            { Names.Count: > 0 } => Object(schema, depth),
            _ => null,
        };
    }

    /// <summary>Zero, or the nearest to it that the field can be.</summary>
    private static string Number(FieldSchema schema)
    {
        double number = Math.Min(Math.Max(0, schema.Minimum ?? 0), schema.Maximum ?? double.MaxValue);
        return (schema.IsOnly("integer") ? Math.Ceiling(number) : number).ToString(CultureInfo.InvariantCulture);
    }

    private static string? List(FieldSchema items, int count, int depth) =>
        count == 0 ? "[]" : Of(items, depth + 1) is { } item ? JsonValues.List(Enumerable.Repeat(item, count)) : null;

    private static string Object(FieldSchema schema, int depth) =>
        JsonValues.Object(Required(schema, depth + 1).Where(field => field.Json is not null).Select(field => (field.Name, field.Json!)));
}
