using System.Text.Json;

namespace SuperEditor.Scenes;

/// <summary>
/// What an entity changes of the scene or the prefab it places, in that place only. Where it stands and which way it faces
/// are of the place and no change, and how big it is counts as one.
/// </summary>
public static class PlacedChanges
{
    /// <summary>The scale an entity gives what it places, as the scene commands name it.</summary>
    internal const string Scale = $"{SceneTransform.Component}.{SceneTransform.Scale}";

    /// <summary>
    /// Each change, as the scene commands name it: a component of the entity itself, one inside, such as <c>flame/pointLight</c>,
    /// the <see cref="Scale"/>, or the path of what's taken out. An entity that places nothing has none.
    /// </summary>
    public static IReadOnlyList<string> Of(SceneEntity entity) => entity.PlacedScene is null ? [] :
    [
        .. entity.Components
            .Where(component => component.Key != SceneTransform.Component || component.Value.ValueKind == JsonValueKind.Null || HasScale(component.Value))
            .Select(component => component.Key == SceneTransform.Component && component.Value.ValueKind != JsonValueKind.Null ? Scale : component.Key),
    ];

    /// <summary>The paths of the entities inside that something is changed in, counted from the entity that places them.</summary>
    public static IReadOnlySet<string> Inside(SceneEntity entity) =>
        Of(entity).Select(ScenePath.ParentOf).OfType<string>().ToHashSet(StringComparer.Ordinal);

    /// <summary>The keys that lead to a change from its entity's object in the file.</summary>
    internal static string[] KeysTo(string change) => change == Scale ? [SceneTransform.Component, SceneTransform.Scale] : [change];

    private static bool HasScale(JsonElement transform) => transform.ValueKind == JsonValueKind.Object && transform.TryGetProperty(SceneTransform.Scale, out _);
}
