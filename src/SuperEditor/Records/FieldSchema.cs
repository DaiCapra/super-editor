using System.Globalization;
using System.Text.Json;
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

    private const string NullType = "null";

    /// <summary>The whole file, which a reference points into.</summary>
    private readonly JsonElement _file;

    /// <summary>The schema itself, then what it refers to, then what that refers to. All of them hold for the value.</summary>
    private readonly IReadOnlyList<JsonElement> _parts;

    /// <summary>What the schema says under each word. What it says itself goes before what it refers to says.</summary>
    private readonly Dictionary<string, JsonElement> _words = new(StringComparer.Ordinal);

    /// <summary>The schemas of the fields that were asked for, so that each stays the same object.</summary>
    private readonly Dictionary<string, FieldSchema?> _fields = new(StringComparer.Ordinal);

    private FieldSchema? _items;

    private FieldSchema(JsonElement file, JsonElement schema)
    {
        _file = file;
        _parts = Follow(file, schema);
        foreach (var (word, value) in _parts.SelectMany(part => Members(part)))
        {
            _words.TryAdd(word, value);
        }

        Names = [.. _parts.SelectMany(part => Members(Member(part, "properties"))).Select(field => field.Name).Where(name => name != SchemaKey).Distinct()];
    }

    /// <summary>The names of the fields in the file's order, without <c>$schema</c>. A dictionary has none, as its keys can be anything.</summary>
    public IReadOnlyList<string> Names { get; }

    /// <summary>What a person reads for the field's name, or null when the schema gives it none of its own.</summary>
    public string? Title => Text("title");

    /// <summary>What the field is for, or null when the schema doesn't say.</summary>
    public string? Description => Text("description");

    /// <summary>What it's measured in, such as <c>kg</c>, or null when the schema doesn't say.</summary>
    public string? Unit => TextOf(Hint("unit"));

    /// <summary>The heading it goes under with others, or null when it has none.</summary>
    public string? Group => TextOf(Hint("group")) is { } name && !string.IsNullOrWhiteSpace(name) ? name : null;

    /// <summary>When it applies, or null when it always does or the schema says it in a way this doesn't know.</summary>
    public FieldCondition? ShowIf => TextOf(Member(Hint("showIf"), "field")) is { } name && Member(Hint("showIf"), "is") is { ValueKind: JsonValueKind.Array } values
        ? new FieldCondition(name, [.. values.EnumerateArray()])
        : null;

    /// <summary>What it holds when its type alone doesn't say, such as <c>modelRef</c>, or null. The engine has the list, and it may grow.</summary>
    public string? Kind => TextOf(Hint("kind"));

    /// <summary>The catalogs that a reference can name a record of.</summary>
    public IReadOnlyList<string> To => TextsIn(Hint("to"));

    /// <summary>Whether it's the name of a model or of a record.</summary>
    public bool NamesSomething => IsOnly("string") && (IsModel || Kind == "ref");

    /// <summary>Whether it's the name of a model, by itself or for its skeleton.</summary>
    public bool IsModel => Kind is "modelRef" or "rig";

    /// <summary>What each item of a list is, or null when it's no list or the schema doesn't say.</summary>
    public FieldSchema? Items => _items ??= IsOnly("array") && Says("items") is { ValueKind: JsonValueKind.Object } items ? new FieldSchema(_file, items) : null;

    /// <summary>The fewest items a list can have.</summary>
    public int MinItems => (int)Math.Clamp(Number("minItems") ?? 0, 0, int.MaxValue);

    /// <summary>The most items a list can have, or null for no limit.</summary>
    public int? MaxItems => Number("maxItems") is { } most ? (int)Math.Clamp(most, 0, int.MaxValue) : null;

    /// <summary>Whether it's two to four numbers that belong together, such as a position.</summary>
    public bool IsVector => MinItems is >= 2 and <= 4 && MaxItems == MinItems && Items?.IsOnly("integer", "number") == true;

    /// <summary>What it is when a record says nothing, or null when the schema has no default for it.</summary>
    public JsonElement? Default => Says("default");

    /// <summary>The least a number can be, or null for no limit.</summary>
    public double? Minimum => Number("minimum");

    /// <summary>The most a number can be, or null for no limit.</summary>
    public double? Maximum => Number("maximum");

    /// <summary>The only values it can have, or none when it isn't one of a list.</summary>
    public IReadOnlyList<JsonElement> Choices => [.. ItemsIn(Says("enum"))];

    /// <summary>Whether it can be null.</summary>
    public bool AllowsNull => Types.Contains(NullType) || Choices.Any(choice => choice.ValueKind == JsonValueKind.Null);

    /// <summary>The kinds of value it can be, as JSON Schema calls them, such as <c>integer</c>. It's empty when the schema doesn't say.</summary>
    private IReadOnlyList<string> Types => TextOf(Says("type")) is { } type ? [type] : TextsIn(Says("type"));

    /// <summary>Whether it describes an object, with fields of its own or with the values of a dictionary.</summary>
    public bool HasFields => _parts.Any(part =>
        Member(part, "properties") is { ValueKind: JsonValueKind.Object } || Member(part, "additionalProperties") is { ValueKind: JsonValueKind.Object });

    /// <summary>Whether it's one of these kinds of value, or null when it can be, and never anything else.</summary>
    public bool IsOnly(params ReadOnlySpan<string> types)
    {
        string[] known = [.. Types.Where(type => type != NullType)];
        return known.Length > 0 && !known.AsSpan().ContainsAnyExcept(types);
    }

    /// <summary>Reads a schema file's text.</summary>
    /// <exception cref="JsonException">It isn't JSON, or it isn't an object.</exception>
    public static FieldSchema Read(string json)
    {
        JsonElement file;
        try
        {
            file = JsonFiles.Parse(json);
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
        if (!_fields.TryGetValue(name, out var field))
        {
            field = Make(name);
            _fields[name] = field;
        }

        return field;
    }

    private FieldSchema? Make(string name)
    {
        var schema = _parts.Select(part => Member(Member(part, "properties"), name)).FirstOrDefault(field => field is not null)
            ?? _parts.Select(part => Member(part, "additionalProperties")).FirstOrDefault(value => value is { ValueKind: JsonValueKind.Object });
        return schema is { } known ? new FieldSchema(_file, known) : null;
    }

    /// <summary>Whether a field has to be there, as it has no default.</summary>
    public bool Requires(string name) => _parts.Any(part => TextsIn(Member(part, "required")).Contains(name));

    private JsonElement? Says(string word) => _words.TryGetValue(word, out var value) ? value : null;

    /// <summary>What the engine says for editors under a word, which is no part of JSON Schema.</summary>
    private JsonElement? Hint(string word) => Member(Says("x-super"), word);

    private string? Text(string word) => TextOf(Says(word));

    private double? Number(string word) => Says(word) is { ValueKind: JsonValueKind.Number } number ? number.GetDouble() : null;

    /// <summary>A schema and what it refers to, in turn. It stops at a reference it has already followed, as that goes in a circle.</summary>
    private static List<JsonElement> Follow(JsonElement file, JsonElement schema)
    {
        var parts = new List<JsonElement> { schema };
        var followed = new HashSet<string>();
        while (TextOf(Member(parts[^1], "$ref")) is { } reference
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
    private static JsonElement? Member(JsonElement? value, string key) =>
        Members(value).Where(member => member.Name == key).Select(member => (JsonElement?)member.Value).FirstOrDefault();

    private static string? TextOf(JsonElement? value) => JsonValues.TextOf(value);

    /// <summary>The items of a list, or none for anything else.</summary>
    private static IEnumerable<JsonElement> ItemsIn(JsonElement? value) => value is { ValueKind: JsonValueKind.Array } list ? list.EnumerateArray() : [];

    /// <summary>The items of a list that are texts.</summary>
    private static IReadOnlyList<string> TextsIn(JsonElement? value) => [.. ItemsIn(value).Select(item => TextOf(item)).OfType<string>()];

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

/// <summary>That a field only means something while another field beside it has one of these values.</summary>
public sealed record FieldCondition(string Field, IReadOnlyList<JsonElement> Values)
{
    /// <summary>Whether a value of the other field is one of them.</summary>
    public bool Holds(JsonElement value) => Values.Any(known => JsonValues.Same(known.GetRawText(), value.GetRawText()));
}
