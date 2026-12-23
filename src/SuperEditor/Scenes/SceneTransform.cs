using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Super;

namespace SuperEditor.Scenes;

/// <summary>
/// An entity's transform as the numbers its file writes: where it is, how far it's turned round x, y and z in degrees,
/// and how many times its size it is along each. What the file leaves out has the value it gets by being left out.
/// </summary>
public readonly record struct TransformValues(Vector3 Position, Vector3 Rotation, Vector3 Scale)
{
    public static TransformValues Identity { get; } = new(Vector3.Zero, Vector3.Zero, Vector3.One);

    /// <summary>One of the three, by the name it has in the file.</summary>
    public Vector3 Named(string name) => name switch
    {
        SceneTransform.Position => Position,
        SceneTransform.Rotation => Rotation,
        SceneTransform.Scale => Scale,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "A transform has no value by this name."),
    };
}

/// <summary>
/// Reads an entity's <c>transform</c> component: a <c>position</c>, a <c>rotation</c> in degrees round x, y and z, and
/// a <c>scale</c> that is one number or three. Each can be left out, and one that isn't written that way is read as
/// if it were left out: saying what's wrong with a value is the schema's job.
/// </summary>
public static class SceneTransform
{
    public const string Component = "transform";
    public const string Position = "position";
    public const string Rotation = "rotation";
    public const string Scale = "scale";

    /// <summary>The order a transform's values are written in, which a new one is put into its place by.</summary>
    public static IReadOnlyList<string> Order { get; } = [Position, Rotation, Scale];

    /// <summary>The numbers an entity's file has for its transform, or null for an entity with no transform.</summary>
    public static TransformValues? Values(SceneEntity entity)
    {
        if (!entity.Components.TryGetValue(Component, out var json))
        {
            return null;
        }

        if (json.ValueKind != JsonValueKind.Object)
        {
            return TransformValues.Identity;
        }

        return new TransformValues(Vector(json, Position) ?? Vector3.Zero, Vector(json, Rotation) ?? Vector3.Zero, Sizes(json) ?? Vector3.One);
    }

    /// <summary>Three numbers as a scene file writes them, such as <c>[0, 0.5, -2]</c>.</summary>
    public static string Json(Vector3 value) => $"[{Number(value.X)}, {Number(value.Y)}, {Number(value.Z)}]";

    /// <summary>
    /// A number as a scene file writes it: as short as it can be and still be read back as the same number, whatever the
    /// machine's language.
    /// </summary>
    internal static string Number(float value) => value == 0f ? "0" : value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Where the entity's file puts it, counted from its parent, or null for an entity with no transform.</summary>
    public static Transform? Of(SceneEntity entity)
    {
        if (Values(entity) is not { } values)
        {
            return null;
        }

        return new Transform(values.Position, Turned(values.Rotation), values.Scale);
    }

    /// <summary>A turn round x, y and z in degrees, as a scene file writes one, as the turn itself.</summary>
    private static Quaternion Turned(Vector3 degrees) =>
        Quaternion.CreateFromYawPitchRoll(float.DegreesToRadians(degrees.Y), float.DegreesToRadians(degrees.X), float.DegreesToRadians(degrees.Z));

    private static Vector3? Sizes(JsonElement transform)
    {
        if (transform.TryGetProperty(Scale, out var scale) && Number(scale) is { } all)
        {
            return new Vector3(all);
        }

        return Vector(transform, Scale);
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
}
