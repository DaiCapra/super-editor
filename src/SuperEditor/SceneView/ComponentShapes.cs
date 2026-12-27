using System.Numerics;
using System.Text.Json;
using Super;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>A component on an entity somewhere in the world, for making its shape.</summary>
/// <param name="Json">The component's fields.</param>
/// <param name="Components">Everything the entity has, the component too.</param>
/// <param name="World">Where the entity stands.</param>
internal readonly record struct ShapedComponent(JsonElement Json, IReadOnlyDictionary<string, JsonElement> Components, Matrix4x4 World)
{
    /// <summary>A number of it, or null when it has none by that name.</summary>
    public float? Number(string field) => SceneTransform.Number(SceneTransform.Written(Json, field));

    /// <summary>A size of it, which has to be above zero to have a shape.</summary>
    public float? Size(string field) => Number(field) is > 0f and var size ? size : null;

    /// <summary>Three numbers of it, or null when it has none by that name.</summary>
    public Vector3? Vector(string field) => SceneTransform.Vector(Json, field);

    /// <summary>One of its texts, or null.</summary>
    public string? Text(string field) => JsonValues.TextOf(SceneTransform.Written(Json, field));

    /// <summary>A point counted from the entity, in the world.</summary>
    public Vector3 At(Vector3 point) => Vector3.Transform(point, World);

    /// <summary>
    /// The entity's place and turn with this scale in place of its own. What's squashed flat has no turn to tell, and gets
    /// the world's axes.
    /// </summary>
    public Matrix4x4 Scaled(float scale)
    {
        var place = Matrix4x4.CreateScale(scale);
        for (int axis = 0; axis < 3; axis++)
        {
            if (World.GetRow(axis).AsVector3() is var row && row.Length() > 1e-6f)
            {
                place = place.WithRow(axis, new Vector4(Vector3.Normalize(row) * scale, 0f));
            }
        }

        return place.WithRow(3, new Vector4(World.Translation, 1f));
    }

    /// <summary>
    /// How many times its size physics makes a round shape, which can't be squashed: the middle of what the entity is
    /// scaled by along its axes.
    /// </summary>
    public float RoundScale => (World.GetRow(0).AsVector3().Length() + World.GetRow(1).AsVector3().Length() + World.GetRow(2).AsVector3().Length()) / 3f;
}

/// <summary>How a component shows what it covers.</summary>
/// <param name="Component">The component's name in a scene file.</param>
/// <param name="Of">Makes its shape, or null when what it has makes none.</param>
internal sealed record ComponentShape(string Component, Func<ShapedComponent, SceneShape?> Of);

/// <summary>
/// The shape of every component that has one, for the entities that are selected. A shape for another of the engine's is an
/// entry here and nothing else. A game says it of its own in the schema, as <see cref="ShapeHints"/> reads.
/// </summary>
internal static class ComponentShapes
{
    private static readonly Color Light = Color.Hex("#FFD774");
    private static readonly Color Solid = Color.Hex("#8FE37A");
    private static readonly Color Zone = Color.Hex("#6FD6E8");
    internal static readonly Color View = Color.Hex("#A5C8FF");

    /// <summary>What an angle is when a camera doesn't say how wide it sees, in degrees.</summary>
    private const float UsualView = 45f;

    /// <summary>The ways along an entity's axes that a round shape has a point to drag at.</summary>
    private static readonly Vector3[] Ways = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ];

    public static IReadOnlyList<ComponentShape> All { get; } =
    [
        // A light reaches as far however its entity is scaled, and only its place and the way it points go by that.
        new("pointLight", light => light.Size("range") is { } range ? Ball(light.Scaled(1f), light.At(light.Vector("position") ?? Vector3.Zero), "range", range, Light) : null),
        new("spotLight", SpotLight),
        new("collider", Collider),
        new("ambienceZone", zone =>
            zone.Vector("size") is { } size ? Box(zone.Scaled(1f), Vector3.Zero, "size", size, Zone)
            : zone.Size("radius") is { } radius ? Ball(zone.Scaled(1f), zone.World.Translation, "radius", radius, Zone)
            : null),
        new(SceneCameraComponent.Name, camera => CameraOf(camera.Json, camera.World) is { } seen ? new FrustumShape(seen, View) : null),
    ];

    /// <summary>
    /// The camera that an entity's <c>camera</c> component is, where the entity stands, or null when it doesn't say where
    /// it is and what it looks at.
    /// </summary>
    public static Camera? CameraOf(JsonElement component, in Matrix4x4 world)
    {
        var json = new ShapedComponent(component, SceneEntity.NoComponents, world);
        if (json.Vector(SceneCameraComponent.Position) is not { } position || json.Vector(SceneCameraComponent.Target) is not { } target || json.At(position) == json.At(target))
        {
            return null;
        }

        float degrees = json.Number("fieldOfView") is > 0f and < 180f and var angle ? angle : UsualView;
        return new Camera(json.At(position), json.At(target), float.DegreesToRadians(degrees)) { Size = MathF.Max(json.Number("size") ?? 0f, 0f) };
    }

    /// <summary>
    /// A field of a game's own component that its schema says to draw round the entity. Nothing says whether a game scales
    /// it, so it goes by the numbers alone, as the reach of a light does.
    /// </summary>
    public static SceneShape? Hinted(ShapedComponent component, ShapeHint hint)
    {
        var json = component with { Json = SceneTransform.Written(component.Json, hint.Field) is null && hint.Default is { } usual ? With(component.Json, hint.Field, usual) : component.Json };
        return hint.IsBox
            ? json.Vector(hint.Field) is { } size ? Box(json.Scaled(1f), Vector3.Zero, hint.Field, size, Zone) : null
            : json.Size(hint.Field) is { } radius ? Ball(json.Scaled(1f), json.World.Translation, hint.Field, radius, Zone) : null;
    }

    /// <summary>A component with another value for one of its fields.</summary>
    public static JsonElement With(JsonElement component, string field, string json) =>
        SceneComponent.Over(component, JsonFiles.Parse(JsonValues.Object([(field, json)])));

    private static SceneShape? SpotLight(ShapedComponent light)
    {
        var way = Vector3.TransformNormal(light.Vector("direction") is { } direction && direction != Vector3.Zero ? direction : Vector3.UnitZ, light.World);
        if (light.Size("range") is not { } range || light.Size("outerAngle") is not { } degrees || way.LengthSquared() < 1e-12f)
        {
            return null;
        }

        var tip = light.At(light.Vector("position") ?? Vector3.Zero);
        way = Vector3.Normalize(way);
        return new ConeShape(tip, way, range, float.DegreesToRadians(MathF.Min(degrees, 90f)), Light)
        {
            Grips = [new ShapeGrip("range", null, new Vector3(range), tip + way * range, way, 1f)],
        };
    }

    /// <summary>What bumps into things, or an area that only notices them when the entity is a trigger as well.</summary>
    private static SceneShape? Collider(ShapedComponent collider)
    {
        var color = collider.Components.ContainsKey("trigger") ? Zone : Solid;
        var offset = collider.Vector("offset") ?? Vector3.Zero;
        var round = collider.Scaled(collider.RoundScale);
        return collider.Text("shape") switch
        {
            "box" when collider.Vector("size") is { } size => Box(collider.World, offset, "size", size, color),
            "ball" when collider.Size("radius") is { } radius => Ball(round, Vector3.Transform(offset, round), "radius", radius, color),
            "capsule" when collider.Size("radius") is { } radius && collider.Size("height") is { } height => Capsule(round, offset, radius, height, color),
            _ => null,
        };
    }

    /// <summary>A ball that's scaled as <paramref name="place"/> is, with a point to drag at each end of its axes.</summary>
    private static BallShape Ball(in Matrix4x4 place, Vector3 center, string field, float radius, Color color)
    {
        var turned = place;
        float scale = place.GetRow(0).AsVector3().Length();
        return new BallShape(center, radius * scale, color)
        {
            Grips = scale == 0f ? [] : [.. Ways.Select(way => Vector3.TransformNormal(way, turned) / scale).Select(way =>
                new ShapeGrip(field, null, new Vector3(radius), center + way * (radius * scale), way, 1f / scale))],
        };
    }

    /// <summary>A box round a point counted from an entity, with a point to drag in the middle of each side.</summary>
    private static BoxShape? Box(in Matrix4x4 place, Vector3 offset, string field, Vector3 size, Color color)
    {
        if (!(size is { X: >= 0f, Y: >= 0f, Z: >= 0f }))
        {
            return null;
        }

        var center = Vector3.Transform(offset, place);
        var grips = new List<ShapeGrip>(6);
        for (int axis = 0; axis < 3; axis++)
        {
            // The box stays round its middle, so it gets wider by twice what one side goes out.
            var unit = place.GetRow(axis).AsVector3();
            float length = unit.Length();
            if (length > 0f)
            {
                var half = unit * (size[axis] / 2f);
                grips.Add(new ShapeGrip(field, axis, size, center + half, unit / length, 2f / length));
                grips.Add(new ShapeGrip(field, axis, size, center - half, -unit / length, 2f / length));
            }
        }

        return new BoxShape(Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(offset) * place, color) { Grips = grips };
    }

    /// <summary>An upright capsule that stands on a point counted from an entity.</summary>
    private static CapsuleShape? Capsule(in Matrix4x4 place, Vector3 foot, float radius, float height, Color color)
    {
        var up = place.GetRow(1).AsVector3();
        float scale = up.Length();
        if (scale == 0f)
        {
            return null;
        }

        // One that's no higher than it's wide is a ball.
        up /= scale;
        var from = Vector3.Transform(foot, place) + up * (radius * scale);
        var to = from + up * (MathF.Max(height - 2f * radius, 0f) * scale);
        var turned = place;
        return new CapsuleShape(from, to, radius * scale, color)
        {
            Grips =
            [
                new ShapeGrip("height", null, new Vector3(height), to + up * (radius * scale), up, 1f / scale),
                .. Ways.Where(way => way.Y == 0f).Select(way => Vector3.TransformNormal(way, turned) / scale).Select(way =>
                    new ShapeGrip("radius", null, new Vector3(radius), (from + to) / 2f + way * (radius * scale), way, 1f / scale)),
            ],
        };
    }
}
