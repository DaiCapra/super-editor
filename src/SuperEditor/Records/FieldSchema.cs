using System.Globalization;
using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;

namespace SuperEditor.Records;

/// <summary>
/// What a record, or a value in one, can have in it, read from the JSON schema the engine writes for a folder of
/// content. A newer engine may write more than this knows, so whatever it doesn't expect says nothing.
/// </summary>
public sealed class FieldSchema
{
    /// <summary>The engine lets a record name its schema under this key. It's for text editors and isn't one of the record's fields.</summary>
    private const string SchemaKey = "$schema";

    /// <summary>The whole file, which a reference points into.</summary>
    private readonly JsonElement _file;

    /// <summary>The schema itself, then what it refers to, then what that refers to. All of them hold for the value.</summary>
    private readonly IReadOnlyList<JsonElement> _parts;

    private FieldSchema(JsonElement file, JsonElement schema)
    {
        _file = file;
        _parts = Follow(file, schema);
        Names = [.. Fields().Select(field => field.Name).Where(name => name != SchemaKey).Distinct()];
    }

    /// <summary>The names of the fields in the file's order, without <c>$schema</c>. A dictionary has none, as its keys can be anything.</summary>
    public IReadOnlyList<string> Names { get; }

    /// <summary>Whether it describes an object, with fields of its own or with the values of a dictionary.</summary>
    public bool HasFields => _parts.Any(part =>
        Member(part, "properties") is { ValueKind: JsonValueKind.Object } || Member(part, "additionalProperties") is { ValueKind: JsonValueKind.Object });

    /// <summary>Reads a schema file's text.</summary>
    /// <exception cref="JsonException">It isn't JSON, or it isn't an object.</exception>
    public static FieldSchema Read(string json)
    {
        JsonElement file;
        try
        {
            using var document = JsonDocument.Parse(json, JsonFiles.DocumentOptions);
            file = document.RootElement.Clone();
        }
        catch (JsonException e)
        {
            throw new JsonException($"The schema isn't JSON: {JsonFiles.Problem(e)}", e.Path, e.LineNumber, e.BytePositionInLine, e);
        }

        if (file.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The schema isn't an object.");
        }

        return new FieldSchema(file, file);
    }

    /// <summary>
    /// The schema of a field, or of a dictionary's value under any name. Null when there can't be one of that name. It's
    /// made only when it's asked for, since a type that holds itself has no end.
    /// </summary>
    public FieldSchema? Field(string name)
    {
        foreach (var field in Fields())
        {
            if (field.Name == name)
            {
                return new FieldSchema(_file, field.Value);
            }
        }

        foreach (var part in _parts)
        {
            if (Member(part, "additionalProperties") is { ValueKind: JsonValueKind.Object } value)
            {
                return new FieldSchema(_file, value);
            }
        }

        return null;
    }

    /// <summary>Whether a field has to be there, as it has no default.</summary>
    public bool Requires(string name) => _parts.Any(part =>
        Member(part, "required") is { ValueKind: JsonValueKind.Array } required
        && required.EnumerateArray().Any(item => JsonValues.TextOf(item.GetRawText()) == name));

    private IEnumerable<(string Name, JsonElement Value)> Fields() => _parts.SelectMany(part => Members(Member(part, "properties")));

    /// <summary>A schema and what it refers to, in turn. It stops at a reference it has already followed, as that goes in a circle.</summary>
    private static List<JsonElement> Follow(JsonElement file, JsonElement schema)
    {
        var parts = new List<JsonElement> { schema };
        var followed = new HashSet<string>();
        while (Member(parts[^1], "$ref") is { } value
            && JsonValues.TextOf(value.GetRawText()) is { } reference
            && followed.Add(reference)
            && Find(file, reference) is { } target)
        {
            parts.Add(target);
        }

        return parts;
    }

    /// <summary>What a reference such as <c>#/properties/children/items</c> points at, or null when that isn't in the file.</summary>
    private static JsonElement? Find(JsonElement file, string reference)
    {
        if (reference == "#")
        {
            return file;
        }

        if (!reference.StartsWith("#/", StringComparison.Ordinal))
        {
            return null;
        }

        JsonElement? found = file;
        foreach (string step in Uri.UnescapeDataString(reference[2..]).Split('/'))
        {
            // In this order, as "~01" is how "~1" itself is written.
            string key = step.Replace("~1", "/").Replace("~0", "~");
            found = found is { ValueKind: JsonValueKind.Array } list ? Item(list, key) : Member(found, key);
        }

        return found;
    }

    private static JsonElement? Item(JsonElement list, string key) =>
        int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index < list.GetArrayLength() ? list[index] : null;

    /// <summary>The value under a key, or null when it isn't there or this is no object.</summary>
    private static JsonElement? Member(JsonElement? value, string key)
    {
        foreach (var member in Members(value))
        {
            if (member.Name == key)
            {
                return member.Value;
            }
        }

        return null;
    }

    /// <summary>What's in an object, or nothing for anything else.</summary>
    private static IEnumerable<(string Name, JsonElement Value)> Members(JsonElement? value)
    {
        if (value is not { ValueKind: JsonValueKind.Object } known)
        {
            yield break;
        }

        foreach (var property in known.EnumerateObject())
        {
            if (NameOf(property) is { } name)
            {
                yield return (name, property.Value);
            }
        }
    }

    /// <summary>A property's name, or null when it has escapes in it that spell no text, such as <c>\ud800</c>.</summary>
    private static string? NameOf(JsonProperty property)
    {
        try
        {
            return property.Name;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
