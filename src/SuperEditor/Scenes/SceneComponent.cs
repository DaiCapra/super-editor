using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Scenes;

/// <summary>
/// How a scene file writes a component: an object of its fields, or only the value of the one called <c>value</c>, as
/// <c>"model": "models/door.glb"</c> is short for <c>"model": { "value": "models/door.glb" }</c>.
/// </summary>
internal static class SceneComponent
{
    public const string ValueField = "value";

    /// <summary>What the field called <c>value</c> holds, whichever way the component is written, or null when it has none.</summary>
    public static JsonElement? ValueOf(JsonElement component) =>
        component.ValueKind != JsonValueKind.Object ? component : component.TryGetProperty(ValueField, out var value) ? value : null;

    /// <summary>
    /// A component of a placed scene's entity with what's written over it: each field that's written, and the others as
    /// they were. An object in it is changed the same way, and a list as a whole.
    /// </summary>
    /// <remarks>
    /// The game puts a dictionary, a curve and a spline in as a whole too. Only the component's type says that an object
    /// is one, and nothing the editor shows comes from inside one.
    /// </remarks>
    public static JsonElement Over(JsonElement under, JsonElement written) => JsonFiles.Parse(Merged(Whole(under), Whole(written)));

    /// <summary>A component as the object of its fields, whichever way it's written.</summary>
    public static JsonElement AsObject(JsonElement component) =>
        component.ValueKind == JsonValueKind.Object ? component : JsonFiles.Parse(Whole(component));

    private static string Whole(JsonElement component) => component.ValueKind == JsonValueKind.Object
        ? component.GetRawText()
        : JsonValues.Object([(ValueField, component.GetRawText())]);

    private static string Merged(string under, string written)
    {
        var fields = Fields(under);
        foreach (var (name, json) in Fields(written))
        {
            int at = fields.FindIndex(field => field.Name == name);
            if (at < 0)
            {
                fields.Add((name, json));
            }
            else
            {
                bool both = JsonValues.IsObject(fields[at].Json) && JsonValues.IsObject(json);
                fields[at] = (name, both ? Merged(fields[at].Json, json) : json);
            }
        }

        return JsonValues.Object(fields);
    }

    /// <summary>An object's fields, the last of each when one is written twice.</summary>
    private static List<(string Name, string Json)> Fields(string json) =>
        [.. JsonFiles.Parse(json).EnumerateObject().Reverse().DistinctBy(field => field.Name).Reverse().Select(field => (field.Name, field.Value.GetRawText()))];
}
