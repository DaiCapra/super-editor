using System.Numerics;
using System.Text.Json;
using Super;

namespace SuperEditor.Scenes;

/// <summary>
/// Reads an entity's <c>transform</c> component: a <c>position</c>, a <c>rotation</c> in degrees round x, y and z, and
/// a <c>scale</c> that is one number or three. Each can be left out, and one that isn't written that way is read as
/// if it were left out: saying what's wrong with a value is the schema's job.
/// </summary>
public static class SceneTransform
{
    public const string Component = "transform";

    /// <summary>Where the entity's file puts it, counted from its parent, or null for an entity with no transform.</summary>
    public static Transform? Of(SceneEntity entity)
    {
        if (!entity.Components.TryGetValue(Component, out var json))
        {
            return null;
        }

        if (json.ValueKind != JsonValueKind.Object)
        {
            return Transform.Identity;
        }

        var degrees = Vector(json, "rotation") ?? Vector3.Zero;
        var turned = Quaternion.CreateFromYawPitchRoll(Radians(degrees.Y), Radians(degrees.X), Radians(degrees.Z));
        return new Transform(Vector(json, "position") ?? Vector3.Zero, turned, Scale(json) ?? Vector3.One);
    }

    private static Vector3? Scale(JsonElement transform)
    {
        if (transform.TryGetProperty("scale", out var scale) && Number(scale) is { } all)
        {
            return new Vector3(all);
        }

        return Vector(transform, "scale");
    }

    private static Vector3? Vector(JsonElement transform, string name)
    {
        if (!transform.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
        {
            return null;
        }

        return (Number(value[0]), Number(value[1]), Number(value[2])) is ({ } x, { } y, { } z) ? new Vector3(x, y, z) : null;
    }

    private static float? Number(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out float number) && float.IsFinite(number) ? number : null;

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}
