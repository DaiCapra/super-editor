using System.Numerics;
using System.Text.Json;

namespace SuperEditor.Scenes;

/// <summary>
/// What an entity's <c>model</c> component changes about how its model looks. A value that isn't written the way the game
/// reads it counts as left out: saying what's wrong with it is the schema's job.
/// </summary>
/// <param name="Color">What the model's own colours are tinted with, or null to leave them.</param>
/// <param name="Opacity">How much of it shows, from 0 to 1, or null for all of it.</param>
/// <param name="Meshes">The names of the only meshes of it that show, or none for all of them.</param>
public sealed record ModelDress(Vector3? Color, float? Opacity, IReadOnlyList<string> Meshes)
{
    /// <summary>A model as it is.</summary>
    public static ModelDress None { get; } = new(null, null, []);

    public static ModelDress Of(SceneEntity entity)
    {
        if (!entity.Components.TryGetValue(SceneEntity.ModelComponent, out var model) || model.ValueKind != JsonValueKind.Object)
        {
            return None;
        }

        return new ModelDress(
            SceneTransform.Vector(model, "color"),
            SceneTransform.Number(SceneTransform.Written(model, "opacity")) is { } opacity ? Math.Clamp(opacity, 0f, 1f) : null,
            SceneTransform.Written(model, "meshes") is { ValueKind: JsonValueKind.Array } meshes
                ? [.. meshes.EnumerateArray().Where(mesh => mesh.ValueKind == JsonValueKind.String).Select(mesh => mesh.GetString()!)]
                : []);
    }
}
