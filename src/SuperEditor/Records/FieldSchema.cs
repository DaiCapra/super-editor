using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using SuperEditor.Browser;
using SuperEditor.Fields;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Records;

/// <summary>
/// What a record, or a value in one, can have in it, read from the JSON schema the engine writes for a folder of
/// content. A newer engine may write more than this knows, so whatever it doesn't expect says nothing.
/// </summary>
public sealed class FieldSchema : IFieldSchema
{
    /// <summary>The engine lets a record name its schema under this key. It's for text editors and isn't one of the record's fields.</summary>
    private const string SchemaKey = "$schema";

    private const string NullType = "null";

    private static readonly JsonElement Nothing = JsonFiles.Parse("{}");

    /// <summary>The whole file, which a reference points into.</summary>
    private readonly JsonElement _file;

    /// <summary>The schema itself, then what it refers to, then what that refers to. All of them hold for the value.</summary>
    private readonly IReadOnlyList<JsonElement> _parts;

    /// <summary>What the schema says under each word. What it says itself goes before what it refers to says.</summary>
    private readonly Dictionary<string, JsonElement> _words = new(StringComparer.Ordinal);

    /// <summary>
    /// The schemas of the fields that were asked for, so that each stays the same object. The transform's schema is one
    /// for the whole program, so several threads can ask at once, as tests do.
    /// </summary>
    private readonly ConcurrentDictionary<string, FieldSchema?> _fields = new(StringComparer.Ordinal);

    /// <summary>What it is when the file says nothing, whatever the schema's default is, or null when only the schema says.</summary>
    private readonly JsonElement? _given;

    private readonly Lazy<FieldSchema?> _items;
    private readonly Lazy<IReadOnlyList<FieldSchema>> _ways;

    private FieldSchema(JsonElement file, JsonElement schema, JsonElement? given = null)
    {
        _file = file;
        _given = given;
        _items = new(() => IsOnly("array") && Says("items") is { ValueKind: JsonValueKind.Object } items ? new FieldSchema(file, items) : null);
        _ways = new(() => [.. ItemsIn(Says("anyOf")).Where(way => way.ValueKind == JsonValueKind.Object).Select(way => new FieldSchema(file, way))]);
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

    /// <summary>Whether it's the name of something there's a list of: a file, a record, a scene or an entity of the open scene.</summary>
    public bool NamesSomething => FileKind is not null || (IsOnly("string") && Kind is SceneKind or PrefabKind or EntityKind);

    /// <summary>Whether it's the name of a model, by itself or for its skeleton.</summary>
    public bool IsModel => Kind is "modelRef" or "rig";

    /// <summary>What <see cref="Kind"/> is for the name of a scene.</summary>
    internal const string SceneKind = "scene";

    /// <summary>What <see cref="Kind"/> is for the name of a prefab.</summary>
    internal const string PrefabKind = "prefab";

    /// <summary>The names this can have among those of scenes and prefabs, as a file writes them, or null when it's for neither.</summary>
    internal IReadOnlyList<string>? AmongScenes(IReadOnlyList<string> names) =>
        Kind is SceneKind or PrefabKind ? [.. names.Where(name => SceneNames.IsPrefab(name) == (Kind == PrefabKind)).Select(SceneNames.Plain)] : null;

    /// <summary>What <see cref="Kind"/> is for the path of an entity in the same scene.</summary>
    internal const string EntityKind = "entity";

    /// <summary>The kind of file it names, or null when it names none that the content browser tells from others.</summary>
    public FileKind? FileKind => !IsOnly("string") ? null : IsModel ? Browser.FileKind.Model : Kind switch
    {
        "ref" => Browser.FileKind.Record,
        "textureRef" => Browser.FileKind.Texture,
        "soundRef" => Browser.FileKind.Sound,
        _ => null,
    };

    /// <summary>What each item of a list is, or null when it's no list or the schema doesn't say.</summary>
    public FieldSchema? Items => _items.Value;

    /// <summary>Each way its value can be written when it has several, such as a component with one field, or none.</summary>
    internal IReadOnlyList<FieldSchema> Ways => _ways.Value;

    /// <summary>The fewest items a list can have.</summary>
    public int MinItems => (int)Math.Clamp(Number("minItems") ?? 0, 0, int.MaxValue);

    /// <summary>The most items a list can have, or null for no limit.</summary>
    public int? MaxItems => Number("maxItems") is { } most ? (int)Math.Clamp(most, 0, int.MaxValue) : null;

    /// <summary>What a dictionary has under each of its keys, or null when it's no dictionary or the schema doesn't say.</summary>
    public FieldSchema? Entries => IsOnly("object") && Names.Count == 0 ? Field("") : null;

    /// <summary>Whether it's two to four numbers that belong together, such as a position.</summary>
    public bool IsVector => MinItems is >= 2 and <= 4 && MaxItems == MinItems && Items?.IsOnly("integer", "number") == true;

    /// <summary>
    /// What it is when a record says nothing, or null when the schema has no default for it. What an object is given counts
    /// as its fields' defaults, so there's nothing in the object itself.
    /// </summary>
    public JsonElement? Default => _given is not { } given ? Says("default")
        : given.ValueKind == JsonValueKind.Object && Names.Count > 0 ? Nothing
        : given;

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

        return file.ValueKind == JsonValueKind.Object ? new FieldSchema(file, file) : throw new JsonException("The schema isn't an object.");
    }

    /// <summary>
    /// The schema of a field, or of a dictionary's value under any name. Null when there can't be one of that name. It's
    /// made only when it's asked for, since a type that holds itself has no end.
    /// </summary>
    public FieldSchema? Field(string name) => _fields.GetOrAdd(name, Make);

    private FieldSchema? Make(string name)
    {
        var schema = _parts.Select(part => Member(Member(part, "properties"), name)).FirstOrDefault(field => field is not null)
            ?? _parts.Select(part => Member(part, "additionalProperties")).FirstOrDefault(value => value is { ValueKind: JsonValueKind.Object });
        return schema is { } known ? new FieldSchema(_file, known, Member(_given, name)) : null;
    }

    /// <summary>
    /// The same for a value that's written over another, such as a component of an entity that has it from the scene it
    /// places: what isn't written is what that other one has, at any depth.
    /// </summary>
    internal FieldSchema Over(JsonElement given) => new(_file, _parts[0], given);

    /// <summary>The schemas that the file keeps under a name to refer to, such as those of a scene's <c>components</c>, in its order.</summary>
    public IReadOnlyList<(string Name, FieldSchema Schema)> Definitions(string group) =>
        [.. Members(Member(Member(_file, "$defs"), group)).DistinctBy(schema => schema.Name).Select(schema => (schema.Name, new FieldSchema(_file, schema.Value)))];

    /// <summary>Whether a field has to be there, as it has no default.</summary>
    public bool Requires(string name) => Member(_given, name) is null && _parts.Any(part => TextsIn(Member(part, "required")).Contains(name));

    /// <summary>What the schema says under a word of JSON Schema's, such as <c>maximum</c>, or null when it doesn't.</summary>
    public JsonElement? Says(string word) => _words.TryGetValue(word, out var value) ? value : null;

    /// <summary>What the engine says for editors under a word, which is no part of JSON Schema.</summary>
    public JsonElement? Hint(string word) => Member(Says("x-super"), word);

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
    private static JsonElement? Find(JsonElement file, string reference) =>
        reference == "#" ? file
        : !reference.StartsWith("#/", StringComparison.Ordinal) ? null
        : Uri.UnescapeDataString(reference[2..]).Split('/').Aggregate((JsonElement?)file, (found, step) =>
        {
            // In this order, as "~01" is how "~1" itself is written.
            string key = step.Replace("~1", "/").Replace("~0", "~");
            return found is { ValueKind: JsonValueKind.Array } list ? Item(list, key) : Member(found, key);
        });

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
    private static IEnumerable<(string Name, JsonElement Value)> Members(JsonElement? value) => value is { ValueKind: JsonValueKind.Object } known
        ? known.EnumerateObject().Select(member => (Name: NameOf(member)!, member.Value)).Where(member => member.Name is not null)
        : [];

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
