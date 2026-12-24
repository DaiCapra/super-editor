using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>A value of an entity in a scene, by the entity's path and the keys that lead to it from there.</summary>
public sealed record SceneText(string Entity, IReadOnlyList<string> Keys)
{
    /// <summary>What an answer calls it, such as <c>lever opens</c>.</summary>
    public string Name => $"{Entity} {string.Join('.', Keys)}";
}

/// <summary>
/// Finds texts in a scene's components, such as the ones that name an entity by its path. A component's schema will say
/// which of its values do that. Until there are schemas, any text that's the entity's whole path is taken for one.
/// </summary>
public static class SceneTexts
{
    /// <summary>
    /// The values that have such a text: the text itself, or the list it's in at any depth. They come in the order the
    /// file has them.
    /// </summary>
    public static IReadOnlyList<SceneText> In(Scene? scene, Func<string, bool> wanted) =>
        [.. (scene?.Entities ?? []).SelectMany(entity => In(entity, wanted))];

    /// <summary>The names of the values that say an entity's path, or the path of one under it.</summary>
    public static IReadOnlyList<string> Naming(Scene? scene, string entity) =>
        [.. In(scene, text => ScenePath.IsWithin(text, entity)).Select(value => value.Name)];

    private static IEnumerable<SceneText> In(SceneEntity entity, Func<string, bool> wanted) =>
        entity.Components.SelectMany(component => In(entity.Path, [component.Key], component.Value, wanted))
            .Concat(entity.Children.SelectMany(child => In(child, wanted)));

    private static IEnumerable<SceneText> In(string entity, string[] keys, JsonElement value, Func<string, bool> wanted) =>
        value.ValueKind == JsonValueKind.Object
            ? value.EnumerateObject().SelectMany(property => In(entity, [.. keys, property.Name], property.Value, wanted))
            : Has(value, wanted) ? [new SceneText(entity, keys)] : [];

    private static bool Has(JsonElement value, Func<string, bool> wanted) => value.ValueKind switch
    {
        JsonValueKind.String => JsonValues.TextOf(value) is { } text && wanted(text),
        JsonValueKind.Array => value.EnumerateArray().Any(item => Has(item, wanted)),
        JsonValueKind.Object => value.EnumerateObject().Any(property => Has(property.Value, wanted)),
        _ => false,
    };
}
