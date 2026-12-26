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
    /// <summary>Those of a transform with nothing in it, which changes nothing.</summary>
    public static TransformValues Unchanged { get; } = new(Vector3.Zero, Vector3.Zero, Vector3.One);

    /// <summary>One of the three, by the name it has in the file.</summary>
    public Vector3 Named(string name) => name switch
    {
        SceneTransform.Position => Position,
        SceneTransform.Rotation => Rotation,
        SceneTransform.Scale => Scale,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "A transform has no value by this name."),
    };

    /// <summary>The same with another value for one of the three, by the name it has in the file.</summary>
    public TransformValues With(string name, Vector3 value) => name switch
    {
        SceneTransform.Position => this with { Position = value },
        SceneTransform.Rotation => this with { Rotation = value },
        SceneTransform.Scale => this with { Scale = value },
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
    public static TransformValues? Values(SceneEntity entity) => Values(entity.Components);

    /// <summary>The numbers of the transform among these components, or null when there's none.</summary>
    public static TransformValues? Values(IReadOnlyDictionary<string, JsonElement> components) =>
        components.TryGetValue(Component, out var json) ? Values(json) : null;

    /// <summary>The numbers a transform has.</summary>
    public static TransformValues Values(JsonElement transform) => new(
        Vector(transform, Position) ?? TransformValues.Unchanged.Position,
        Vector(transform, Rotation) ?? TransformValues.Unchanged.Rotation,
        Sizes(transform) ?? TransformValues.Unchanged.Scale);

    /// <summary>Three numbers as a scene file writes them, such as <c>[0, 0.5, -2]</c>.</summary>
    public static string Json(Vector3 value) => $"[{Number(value.X)}, {Number(value.Y)}, {Number(value.Z)}]";

    /// <summary>
    /// A number as a scene file writes it: as short as it can be and still be read back as the same number, whatever the
    /// machine's language.
    /// </summary>
    internal static string Number(float value) => value == 0f ? "0" : value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Where the entity's file puts it, counted from its parent, or null for an entity with no transform.</summary>
    public static Transform? Of(SceneEntity entity) =>
        Values(entity) is { } values ? Of(values) : null;

    /// <summary>The place these numbers are, counted from the entity's parent.</summary>
    public static Transform Of(TransformValues values) => new(values.Position, Turned(values.Rotation), values.Scale);

    /// <summary>Whether an entity's file writes its scale as three numbers, and not as one for all three axes.</summary>
    public static bool HasThreeScales(SceneEntity entity) =>
        entity.Components.TryGetValue(Component, out var transform) && Written(transform, Scale) is { ValueKind: JsonValueKind.Array };

    /// <summary>
    /// A scale as a scene file writes it: a single number for one that's the same along each axis, unless
    /// <paramref name="three"/> are wanted.
    /// </summary>
    public static string ScaleJson(Vector3 scale, bool three) =>
        !three && scale == new Vector3(scale.X) ? Number(scale.X) : Json(scale);

    /// <summary>A turn round x, y and z in degrees, as a scene file writes one, as the turn itself.</summary>
    internal static Quaternion Turned(Vector3 degrees) =>
        Quaternion.CreateFromYawPitchRoll(float.DegreesToRadians(degrees.Y), float.DegreesToRadians(degrees.X), float.DegreesToRadians(degrees.Z));

    private static Vector3? Sizes(JsonElement transform) =>
        Number(Written(transform, Scale)) is { } all ? new Vector3(all) : Vector(transform, Scale);

    /// <summary>The three numbers a component has under a name, or null when that isn't what's there.</summary>
    internal static Vector3? Vector(JsonElement component, string name) =>
        Written(component, name) is { ValueKind: JsonValueKind.Array } list && list.GetArrayLength() == 3
            && (Number(list[0]), Number(list[1]), Number(list[2])) is ({ } x, { } y, { } z) ? new Vector3(x, y, z) : null;

    internal static JsonElement? Written(JsonElement component, string name) =>
        component.ValueKind == JsonValueKind.Object && component.TryGetProperty(name, out var value) ? value : null;

    internal static float? Number(JsonElement? value) =>
        value is { ValueKind: JsonValueKind.Number } written && written.TryGetSingle(out float number) && float.IsFinite(number) ? number : null;
}
