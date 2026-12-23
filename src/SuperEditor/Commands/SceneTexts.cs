using System.Text.Json;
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
    public static IReadOnlyList<SceneText> In(Scene? scene, Func<string, bool> wanted)
    {
        var found = new List<SceneText>();
        AddFrom(scene?.Entities ?? [], wanted, found);
        return found;
    }

    /// <summary>The names of the values that say an entity's path, or the path of one under it.</summary>
    public static IReadOnlyList<string> Naming(Scene? scene, string entity) =>
        [.. In(scene, text => text == entity || ScenePath.IsUnder(text, entity)).Select(value => value.Name)];

    private static void AddFrom(IReadOnlyList<SceneEntity> entities, Func<string, bool> wanted, List<SceneText> found)
    {
        foreach (var entity in entities)
        {
            foreach (var (component, value) in entity.Components)
            {
                AddFrom(entity.Path, [component], value, wanted, found);
            }

            AddFrom(entity.Children, wanted, found);
        }
    }

    private static void AddFrom(string entity, string[] keys, JsonElement value, Func<string, bool> wanted, List<SceneText> found)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                AddFrom(entity, [.. keys, property.Name], property.Value, wanted, found);
            }
        }
        else if (Has(value, wanted))
        {
            found.Add(new SceneText(entity, keys));
        }
    }

    private static bool Has(JsonElement value, Func<string, bool> wanted) => value.ValueKind switch
    {
        JsonValueKind.String => JsonValues.TextOf(value.GetRawText()) is { } text && wanted(text),
        JsonValueKind.Array => value.EnumerateArray().Any(item => Has(item, wanted)),
        JsonValueKind.Object => value.EnumerateObject().Any(property => Has(property.Value, wanted)),
        _ => false,
    };
}
