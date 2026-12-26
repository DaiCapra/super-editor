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
    public static string? Of(FieldSchema schema, int depth = 0) => schema switch
    {
        _ when depth > Deepest || schema.NamesSomething => null,
        _ when schema.Choices.Where(choice => choice.ValueKind != JsonValueKind.Null).Select(JsonValues.Spaced).FirstOrDefault() is { } first => first,
        _ when schema.IsOnly("boolean") => "false",
        _ when schema.IsOnly("integer", "number") => Number(schema),
        _ when schema.IsOnly("string") => "\"\"",
        { Items: not null, MinItems: 0 } => "[]",
        { Items: { } items } => Of(items, depth + 1) is { } item ? JsonValues.List(Enumerable.Repeat(item, schema.MinItems)) : null,
        { Entries: not null } => "{}",
        { Names.Count: > 0 } => JsonValues.Object(Required(schema, depth + 1).Where(field => field.Json is not null).Select(field => (field.Name, field.Json!))),
        _ => null,
    };

    /// <summary>
    /// The fields an object has to have, each with a first value: null when it can be that, and otherwise as above. A text
    /// that the schema says is the name of something, such as an effect, has none, as no such thing has an empty name.
    /// </summary>
    public static IEnumerable<(string Name, string? Json)> Required(FieldSchema schema, int depth = 0) =>
        from name in schema.Names.Where(schema.Requires)
        let field = schema.Field(name)!
        select (name, field.AllowsNull ? "null" : field.IsOnly("string") && field.Kind is not null ? null : Of(field, depth));

    /// <summary>Zero, or the nearest to it that the field can be.</summary>
    private static string Number(FieldSchema schema)
    {
        double number = Math.Min(Math.Max(0, schema.Minimum ?? 0), schema.Maximum ?? double.MaxValue);
        return (schema.IsOnly("integer") ? Math.Ceiling(number) : number).ToString(CultureInfo.InvariantCulture);
    }
}
