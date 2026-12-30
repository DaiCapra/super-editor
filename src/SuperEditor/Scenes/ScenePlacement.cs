using System.Numerics;
using System.Text.Json;
using Super;

namespace SuperEditor.Scenes;

/// <summary>What the scene view shows for an entity.</summary>
public enum PlacedLook
{
    /// <summary>Nothing: it has no place of its own, or it only holds the scene placed on it.</summary>
    None,

    /// <summary>Its model, or a box standing on the entity's origin while there's none to show.</summary>
    Model,

    /// <summary>Its three axes, for an entity with a place and neither a model nor an icon.</summary>
    Marker,

    /// <summary>The icon of one of its components, for an entity with no model.</summary>
    Icon,

    /// <summary>A box in a colour that says the scene placed here couldn't be shown.</summary>
    Missing,
}

/// <summary>
/// An entity as it stands in the open scene's world: one of the scene's own, or one inside a scene placed in it.
/// </summary>
/// <param name="Key">Its name among everything placed, which is its path in the <see cref="WholeScene"/>, such as <c>torch-left//flame</c>.</param>
/// <param name="Owner">The path of the open scene's entity that a click on this picks.</param>
/// <param name="Parent">The key of the entity it counts its place from, or null at the top.</param>
/// <param name="Local">Its place counted from its parent. An entity with no transform stands on its parent.</param>
/// <param name="World">Its place in the world.</param>
/// <param name="Model">What its <c>model</c> component names, or null when it has none.</param>
public sealed record PlacedEntity(string Key, string Owner, string? Parent, Transform Local, Matrix4x4 World, PlacedLook Look, string? Model = null)
{
    /// <summary>How far each of a marker's axes reaches, before the entity's own scale.</summary>
    public const float MarkerSize = 0.3f;

    /// <summary>A stand-in box counted from its entity: one unit wide, standing on the entity's origin.</summary>
    public static Transform StandIn { get; } = Transform.At(new Vector3(0f, 0.5f, 0f));

    /// <summary>The box round its model, or null while that isn't known. A <see cref="StandIn"/> shows for it then.</summary>
    public ModelBox? Size { get; init; }

    /// <summary>What its <c>model</c> component changes about how the model looks.</summary>
    public ModelDress Dress { get; init; } = ModelDress.None;

    /// <summary>What the entity has, by name, which its shapes are drawn from. It's empty where that isn't known.</summary>
    public IReadOnlyDictionary<string, JsonElement> Components { get; init; } = SceneEntity.NoComponents;

    /// <summary>The icon it shows as, for one that does.</summary>
    public ComponentIcon? Icon { get; init; }

    /// <summary>Where in the world its icon is.</summary>
    public Vector3 IconPlace => Vector3.Transform(Icon?.PlaceIn(Components) ?? Vector3.Zero, World);

    /// <summary>
    /// The box round it in the world, as the cube one unit wide moved by this, or null when nothing shows. It's
    /// what a click hits and what a selection is drawn round, but for an icon: that's as big as it is on the screen, and
    /// this is only how much room there is round it when it's framed.
    /// </summary>
    public Matrix4x4? Box => Look switch
    {
        PlacedLook.None => null,
        PlacedLook.Marker => Matrix4x4.CreateScale(2f * MarkerSize) * World,
        PlacedLook.Icon => Matrix4x4.CreateScale(2f * MarkerSize) * Matrix4x4.CreateTranslation(IconPlace),
        PlacedLook.Model when Size is { } size => size.Matrix * World,
        _ => StandIn.Matrix * World,
    };
}

/// <summary>Works out where everything in a scene stands, and in the scenes placed in it.</summary>
public static class ScenePlacement
{
    /// <summary>The corners of the unit cube that an entity's box is, before the box moves them.</summary>
    internal static readonly Vector3[] Corners =
        [.. Enumerable.Range(0, 8).Select(i => new Vector3(i & 1, (i >> 1) & 1, i >> 2) - new Vector3(0.5f))];

    /// <summary>Everything in a scene and in the scenes it places, parents before their children.</summary>
    public static IReadOnlyList<PlacedEntity> Of(WholeScene whole)
    {
        var placed = new List<PlacedEntity>(whole.Scene.All.Count);
        Lay(whole.Scene.Entities, null, Matrix4x4.Identity);
        return placed;

        void Lay(IReadOnlyList<SceneEntity> entities, string? parent, Matrix4x4 parentWorld)
        {
            foreach (var entity in entities)
            {
                var local = SceneTransform.Of(entity) ?? Transform.Identity;
                var world = local.Matrix * parentWorld;
                var icon = ComponentIcons.Of(entity.Components, entity.HasTransform);
                var look = LookOf(entity, whole.IsMissing(entity.Path), icon);
                placed.Add(new PlacedEntity(entity.Path, WholeScene.OwnerOf(entity.Path), parent, local, world, look, entity.Model)
                {
                    Size = ModelBox.OfShape(entity.Model),
                    Dress = ModelDress.Of(entity),
                    Components = entity.Components,
                    Icon = icon,
                });
                Lay(entity.Children, entity.Path, world);
            }
        }
    }

    private static PlacedLook LookOf(SceneEntity entity, bool missing, ComponentIcon? icon) => entity switch
    {
        { HasModel: true } => PlacedLook.Model,
        _ when missing => PlacedLook.Missing,

        // What it holds stands for it.
        { PlacedScene: not null } => PlacedLook.None,
        _ when icon is not null => PlacedLook.Icon,
        { HasTransform: true } => PlacedLook.Marker,
        _ => PlacedLook.None,
    };

    /// <summary>The same entities, each with the box round its model from <paramref name="boxes"/>, by the model's name.</summary>
    public static IReadOnlyList<PlacedEntity> Sized(IReadOnlyList<PlacedEntity> placed, IReadOnlyDictionary<string, ModelBox> boxes) =>
        boxes.Count == 0 ? placed : [.. placed.Select(one => one.Model is { } model && boxes.TryGetValue(model, out var box) ? one with { Size = box } : one)];

    /// <summary>What's placed under a key, or null when nothing is.</summary>
    public static PlacedEntity? Find(IReadOnlyList<PlacedEntity> placed, string key) => placed.FirstOrDefault(entity => entity.Key == key);

    /// <summary>
    /// The same entities with other transforms for some, by their keys and counted from their parents, and everything
    /// under those moved along. Only those are worked out again, so it can be done on every tick of a drag.
    /// </summary>
    public static IReadOnlyList<PlacedEntity> Moved(IReadOnlyList<PlacedEntity> placed, IReadOnlyDictionary<string, TransformValues> transforms)
    {
        var worlds = new Dictionary<string, Matrix4x4>(StringComparer.Ordinal);

        // Parents come before their children, so where one that moved stands is known when its children's turn comes.
        return
        [
            .. placed.Select(one =>
                transforms.TryGetValue(one.Key, out var values) ? Put(one with { Local = SceneTransform.Of(values) }, Above(one))
                : one.Parent is { } over && worlds.TryGetValue(over, out var world) ? Put(one, world)
                : one),
        ];

        Matrix4x4 Above(PlacedEntity one) =>
            one.Parent is not { } parent ? Matrix4x4.Identity
            : worlds.TryGetValue(parent, out var world) ? world
            : Find(placed, parent)?.World ?? Matrix4x4.Identity;

        PlacedEntity Put(PlacedEntity one, Matrix4x4 parentWorld) => one with { World = worlds[one.Key] = one.Local.Matrix * parentWorld };
    }

    /// <summary>
    /// The middle of the boxes of everything <paramref name="belongs"/> picks, and how far from it they reach, or null
    /// when none of it shows.
    /// </summary>
    public static (Vector3 Center, float Radius)? Bounds(IReadOnlyList<PlacedEntity> placed, Func<PlacedEntity, bool> belongs)
    {
        var boxes = placed.Where(belongs).Select(entity => entity.Box).OfType<Matrix4x4>();
        Vector3[] points = [.. boxes.SelectMany(box => Corners.Select(corner => Vector3.Transform(corner, box)))];
        if (points.Length == 0)
        {
            return null;
        }

        var min = points.Aggregate(Vector3.Min);
        var max = points.Aggregate(Vector3.Max);
        return ((min + max) * 0.5f, Vector3.Distance(min, max) * 0.5f);
    }

    /// <summary>
    /// The owner of what's at a point of the picture, or null when nothing is: the nearest icon there, and else the nearest
    /// box. An icon is small and shows through what's in front of it, so someone who points at one means it. A camera sees
    /// <paramref name="screen"/> of the picture, in interface units.
    /// </summary>
    public static string? Pick(IReadOnlyList<PlacedEntity> placed, in Camera camera, Vector2 screen, Vector2 point) =>
        Hit(placed, camera, screen, point)?.Owner;

    /// <summary>The same as the thing itself, which can be inside a placed scene.</summary>
    public static PlacedEntity? Hit(IReadOnlyList<PlacedEntity> placed, in Camera camera, Vector2 screen, Vector2 point) =>
        IconAt(placed, camera, screen, point) ?? Nearest(placed, camera.Ray(point, screen));

    /// <summary>The nearest entity whose icon is at a point of the picture, or null when none is.</summary>
    private static PlacedEntity? IconAt(IReadOnlyList<PlacedEntity> placed, in Camera camera, Vector2 screen, Vector2 point)
    {
        PlacedEntity? found = null;
        float nearest = float.PositiveInfinity;
        foreach (var entity in placed)
        {
            if (entity.Look == PlacedLook.Icon && camera.Pixel(entity.IconPlace, screen) is { } middle
                && Vector2.Abs(point - middle) is var apart && MathF.Max(apart.X, apart.Y) <= ComponentIcon.Size / 2f
                && Vector3.Distance(entity.IconPlace, camera.Position) is var distance && distance < nearest)
            {
                (found, nearest) = (entity, distance);
            }
        }

        return found;
    }

    /// <summary>
    /// The owner of the nearest box a ray goes through, or null when it goes through none. The ray's direction needn't
    /// be one unit long. An icon has no box to go through.
    /// </summary>
    public static string? Pick(IReadOnlyList<PlacedEntity> placed, Ray ray) => Nearest(placed, ray)?.Owner;

    private static PlacedEntity? Nearest(IReadOnlyList<PlacedEntity> placed, Ray ray) => placed
        .Select(entity => (Entity: entity, Distance: Hit(entity, ray)))
        .Where(hit => hit.Distance < float.PositiveInfinity)
        .OrderBy(hit => hit.Distance)
        .FirstOrDefault().Entity;

    /// <summary>What's at a point of the picture, as <see cref="Pick(IReadOnlyList{PlacedEntity}, in Camera, Vector2, Vector2)"/> finds it: where an icon stands, or where a box starts.</summary>
    public static Vector3? Touched(IReadOnlyList<PlacedEntity> placed, in Camera camera, Vector2 screen, Vector2 point) =>
        IconAt(placed, camera, screen, point)?.IconPlace ?? Touched(placed, camera.Ray(point, screen));

    /// <summary>
    /// Where a ray first enters the box of something, or null when it enters none. A box it starts inside of, such as
    /// that of a room round the camera, doesn't count.
    /// </summary>
    public static Vector3? Touched(IReadOnlyList<PlacedEntity> placed, Ray ray) => placed
        .Select(entity => Hit(entity, ray))
        .Where(distance => distance is > 0f and < float.PositiveInfinity)
        .Min() is { } nearest ? ray.Origin + ray.Direction * nearest : null;

    /// <summary>
    /// The owners of everything whose box shows anywhere inside a rectangle of the picture, in the order they're placed
    /// and each once. It goes by the shape the box has in the picture, which is what's drawn for the entity, and not by
    /// its middle or by a rectangle round it: a box that only passes a corner of the rectangle by isn't in it. What
    /// stands behind something else counts as well. A camera sees <paramref name="screen"/> of the picture.
    /// </summary>
    public static IReadOnlyList<string> Inside(IReadOnlyList<PlacedEntity> placed, in Camera camera, Vector2 screen, Vector2 from, Vector2 to)
    {
        var min = Vector2.Min(from, to);
        var max = Vector2.Max(from, to);
        var owners = new List<string>();
        var found = new HashSet<string>(StringComparer.Ordinal);
        var shape = new List<Vector2>(16);
        foreach (var entity in placed)
        {
            if (entity.Box is { } box && !found.Contains(entity.Owner)
                && PictureShape.Touches(entity.Look == PlacedLook.Icon
                    ? PictureShape.OfSquare(entity.IconPlace, ComponentIcon.Size, camera, screen, shape)
                    : PictureShape.OfBox(box, camera, screen, shape), min, max))
            {
                found.Add(entity.Owner);
                owners.Add(entity.Owner);
            }
        }

        return owners;
    }

    /// <summary>How far along a ray it enters an entity's box, or null when it misses or the entity has none. An icon has none.</summary>
    private static float? Hit(PlacedEntity entity, Ray ray) => entity is { Look: not PlacedLook.Icon, Box: { } box } ? Hit(box, ray) : null;

    /// <summary>
    /// How far along a ray it enters the unit cube moved by <paramref name="box"/>, in lengths of the ray's direction, or
    /// null when it misses. The ray is taken into the box's own space, where the box is lined up with the axes.
    /// </summary>
    public static float? Hit(in Matrix4x4 box, Ray ray)
    {
        if (!Matrix4x4.Invert(box, out var inverse))
        {
            return null;
        }

        var origin = Vector3.Transform(ray.Origin, inverse);
        var direction = Vector3.TransformNormal(ray.Direction, inverse);
        for (int axis = 0; axis < 3; axis++)
        {
            // A ray along two of the faces stays between them, also when it lies in one, which the engine calls a miss.
            if (MathF.Abs(direction[axis]) < 1e-12f && MathF.Abs(origin[axis]) <= 0.5f)
            {
                origin[axis] = 0f;
            }
        }

        return new Ray(origin, direction).HitsBox(new Vector3(-0.5f), new Vector3(0.5f));
    }
}
