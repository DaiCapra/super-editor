using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>A value of an entity in a scene, by the entity's path and the keys that lead to it from there.</summary>
public sealed record SceneText(string Entity, IReadOnlyList<string> Keys)
{
    /// <summary>What an answer calls it, such as <c>lever opens</c>.</summary>
    public string Name => $"{Entity} {string.Join('.', Keys)}";
}

/// <summary>
/// Finds the texts in a scene's components that name an entity by its path. The schema a game writes for its components
/// says which of their values do that, so a model called <c>cube</c> isn't taken for an entity of that name. In a value the
/// schema doesn't know, any text that's an entity's whole path is taken for one.
/// </summary>
/// <param name="fields">What the fields of a component can have in them, by its name, or null when that isn't known.</param>
public sealed class SceneTexts(Func<string, FieldSchema?> fields)
{
    /// <summary>How many ways to write a value are looked into, one inside another, as a schema can lead back to itself.</summary>
    private const int Deepest = 4;

    /// <summary>What the fields of a component can have in them, by its name or its path, or null when that isn't known.</summary>
    public FieldSchema? FieldsOf(string component) => fields(ScenePath.NameOf(component));

    /// <summary>
    /// The values that name such an entity: the text itself, or the list it's in at any depth. They come in the order the
    /// file has them.
    /// </summary>
    /// <param name="could">Whether a text can be an entity's path at all, for a value the schema doesn't know. Without it, any can.</param>
    public IReadOnlyList<SceneText> In(Scene? scene, Func<string, bool> wanted, Func<string, bool>? could = null) =>
        [.. (scene?.All ?? []).SelectMany(entity => entity.Components.SelectMany(component => In(entity.Path, [component.Key], component.Value, wanted, could)))];

    /// <summary>The names of the values that say an entity's path, or the path of one under it.</summary>
    public IReadOnlyList<string> Naming(Scene? scene, string entity) =>
        [.. In(scene, text => ScenePath.IsWithin(text, entity)).Select(value => value.Name)];

    /// <summary>The paths of entities that a value has in it.</summary>
    /// <param name="keys">The keys that lead to the value: its component's first, and then those into that.</param>
    /// <param name="could">Whether a text can be an entity's path, for a value the schema doesn't know.</param>
    public IEnumerable<string> Named(IReadOnlyList<string> keys, JsonElement value, Func<string, bool> could) =>
        SchemaOf(keys, value) is { } schema
            ? new SchemaTexts(schema).In(value).Where(found => found.Schema.Kind == FieldSchema.EntityKind).Select(found => found.Text)
            : Texts(value).Where(could);

    private IEnumerable<SceneText> In(string entity, string[] keys, JsonElement value, Func<string, bool> wanted, Func<string, bool>? could) =>
        value.ValueKind == JsonValueKind.Object
            ? value.EnumerateObject().SelectMany(property => In(entity, [.. keys, property.Name], property.Value, wanted, could))
            : Texts(value).Any(wanted) && Named(keys, value, text => could?.Invoke(text) ?? true).Any(wanted) ? [new SceneText(entity, keys)] : [];

    /// <summary>What the schema says of the value that keys lead to, or null when it doesn't have it.</summary>
    private FieldSchema? SchemaOf(IReadOnlyList<string> keys, JsonElement value)
    {
        // A component that isn't an object is only the value of its main field.
        bool isShort = keys.Count == 1 && value.ValueKind != JsonValueKind.Object;
        return (isShort ? [SceneComponent.ValueField] : keys.Skip(1)).Aggregate(FieldsOf(keys[0]), (schema, key) => FieldOf(schema, key));
    }

    /// <summary>The schema of a field, in whichever way of writing the value has it, or null when none does. A schema that isn't known has none.</summary>
    internal static FieldSchema? FieldOf(FieldSchema? schema, string key, int deep = Deepest) =>
        schema is null ? null
        : schema.Names.Contains(key) || schema.Entries is not null ? schema.Field(key)
        : deep == 0 ? null
        : schema.Ways.Select(way => FieldOf(way, key, deep - 1)).FirstOrDefault(field => field is not null);

    /// <summary>Every text in a value at any depth. A key isn't one.</summary>
    internal static IEnumerable<string> Texts(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => JsonValues.TextOf(value) is { } text ? [text] : [],
        JsonValueKind.Array => value.EnumerateArray().SelectMany(Texts),
        JsonValueKind.Object => value.EnumerateObject().SelectMany(property => Texts(property.Value)),
        _ => [],
    };
}
