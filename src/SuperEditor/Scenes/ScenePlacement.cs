using System.Numerics;
using Super;

namespace SuperEditor.Scenes;

/// <summary>What the scene view shows for an entity.</summary>
public enum PlacedLook
{
    /// <summary>Nothing: it has no place of its own, or the scene placed on it stands for it.</summary>
    None,

    /// <summary>A box standing on the entity's origin, in place of its model.</summary>
    Model,

    /// <summary>Its three axes, for an entity with a place and no model.</summary>
    Marker,

    /// <summary>A box in a colour that says the scene placed here couldn't be shown.</summary>
    Missing,
}

/// <summary>
/// An entity as it stands in the open scene's world: one of the scene's own, or one inside a scene placed in it.
/// </summary>
/// <param name="Key">
/// Its name among everything placed: its path, and for an entity inside a placed scene, the placing entity's key, two
/// slashes and its path in that scene, such as <c>torch-left//flame</c>.
/// </param>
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

    /// <summary>
    /// The box that stands for it in the world, as the cube one unit wide moved by this, or null when nothing shows. It's
    /// what a click hits and what a selection is drawn round.
    /// </summary>
    public Matrix4x4? Box => Look switch
    {
        PlacedLook.None => null,
        PlacedLook.Marker => Matrix4x4.CreateScale(2f * MarkerSize) * World,
        _ => StandIn.Matrix * World,
    };
}

/// <summary>
/// A placed scene that couldn't be laid out: the entity that places it, under its key, and whether that's because the
/// scene is already being laid out round it. When it isn't, no such scene could be read.
/// </summary>
public sealed record Unplaced(string Key, SceneEntity Entity, bool Loops);

/// <summary>Works out where everything in a scene stands, with the scenes placed in it laid out inside it.</summary>
public static class ScenePlacement
{
    private const string InnerSeparator = "//";

    /// <summary>
    /// Everything in <paramref name="scene"/>, parents before their children. <paramref name="find"/> gives a placed
    /// scene by its name, or null when there's none. A scene placed inside itself, straight away or through others,
    /// isn't laid out again. <paramref name="name"/> is the scene's own name, so placing it counts as that.
    /// <paramref name="unplaced"/> hears of each placed scene that couldn't be laid out.
    /// </summary>
    public static IReadOnlyList<PlacedEntity> Of(Scene scene, string name, Func<string, Scene?> find, Action<Unplaced>? unplaced = null)
    {
        var placed = new List<PlacedEntity>(scene.Count);
        var open = new HashSet<string>(StringComparer.Ordinal) { name };
        new Walk(find, open, placed, unplaced).Lay(scene.Entities, null, Matrix4x4.Identity, null, string.Empty);
        return placed;
    }

    private sealed class Walk(Func<string, Scene?> find, HashSet<string> open, List<PlacedEntity> placed, Action<Unplaced>? unplaced)
    {
        /// <summary>
        /// Lays out entities under a parent. Inside a placed scene, <paramref name="owner"/> is the entity that placed
        /// it and <paramref name="prefix"/> starts every key.
        /// </summary>
        public void Lay(IReadOnlyList<SceneEntity> entities, string? parent, Matrix4x4 parentWorld, string? owner, string prefix)
        {
            foreach (var entity in entities)
            {
                var local = SceneTransform.Of(entity) ?? Transform.Identity;
                var world = local.Matrix * parentWorld;
                string key = prefix + entity.Path;
                string picks = owner ?? entity.Path;
                bool loops = entity.PlacedScene is { } name && open.Contains(name);
                var inner = entity.PlacedScene is null || loops ? null : find(entity.PlacedScene);
                placed.Add(new PlacedEntity(key, picks, parent, local, world, LookOf(entity, inner is not null), entity.Model));
                if (inner is not null)
                {
                    open.Add(entity.PlacedScene!);
                    Lay(inner.Entities, key, world, picks, key + InnerSeparator);
                    open.Remove(entity.PlacedScene!);
                }
                else if (entity.PlacedScene is not null)
                {
                    unplaced?.Invoke(new Unplaced(key, entity, loops));
                }

                Lay(entity.Children, key, world, owner, prefix);
            }
        }

        private static PlacedLook LookOf(SceneEntity entity, bool laidOut)
        {
            if (entity.HasModel)
            {
                return PlacedLook.Model;
            }

            if (entity.PlacedScene is not null)
            {
                return laidOut ? PlacedLook.None : PlacedLook.Missing;
            }

            return entity.HasTransform ? PlacedLook.Marker : PlacedLook.None;
        }
    }

    /// <summary>What's placed under a key, or null when nothing is.</summary>
    public static PlacedEntity? Find(IReadOnlyList<PlacedEntity> placed, string key)
    {
        int at = IndexOf(placed, key);
        return at < 0 ? null : placed[at];
    }

    /// <summary>
    /// The same entities with the one under a key at another position, counted from its parent, and everything under it
    /// moved along. Only those are worked out again, so it can be done on every tick of a drag. Without such an entity
    /// it's <paramref name="placed"/> itself.
    /// </summary>
    public static IReadOnlyList<PlacedEntity> Moved(IReadOnlyList<PlacedEntity> placed, string key, Vector3 position)
    {
        int at = IndexOf(placed, key);
        if (at < 0)
        {
            return placed;
        }

        PlacedEntity[] moved = [.. placed];
        var from = placed[at].Parent is { } parent && Find(placed, parent) is { } above ? above.World : Matrix4x4.Identity;
        var worlds = new Dictionary<string, Matrix4x4>(StringComparer.Ordinal);
        Put(at, placed[at].Local with { Position = position }, from);

        // What's under an entity follows straight after it, so the first that isn't ends it.
        for (int i = at + 1; i < placed.Count && placed[i].Parent is { } over && worlds.TryGetValue(over, out var world); i++)
        {
            Put(i, placed[i].Local, world);
        }

        return moved;

        void Put(int index, Transform local, in Matrix4x4 parentWorld)
        {
            var world = local.Matrix * parentWorld;
            moved[index] = placed[index] with { Local = local, World = world };
            worlds[placed[index].Key] = world;
        }
    }

    private static int IndexOf(IReadOnlyList<PlacedEntity> placed, string key)
    {
        for (int i = 0; i < placed.Count; i++)
        {
            if (placed[i].Key == key)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// The middle of the boxes of everything <paramref name="belongs"/> picks, and how far from it they reach, or null
    /// when none of it shows.
    /// </summary>
    public static (Vector3 Center, float Radius)? Bounds(IReadOnlyList<PlacedEntity> placed, Func<PlacedEntity, bool> belongs)
    {
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (var entity in placed)
        {
            if (entity.Box is not { } box || !belongs(entity))
            {
                continue;
            }

            for (int corner = 0; corner < 8; corner++)
            {
                var unit = new Vector3((corner & 1) - 0.5f, ((corner >> 1) & 1) - 0.5f, ((corner >> 2) & 1) - 0.5f);
                var point = Vector3.Transform(unit, box);
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
        }

        return min.X > max.X ? null : ((min + max) * 0.5f, Vector3.Distance(min, max) * 0.5f);
    }

    /// <summary>
    /// The owner of the nearest box a ray goes through, or null when it goes through none. The ray's direction needn't
    /// be one unit long.
    /// </summary>
    public static string? Pick(IReadOnlyList<PlacedEntity> placed, Ray ray)
    {
        string? picked = null;
        float nearest = float.PositiveInfinity;
        foreach (var entity in placed)
        {
            if (entity.Box is { } box && Hit(box, ray) is { } distance && distance < nearest)
            {
                nearest = distance;
                picked = entity.Owner;
            }
        }

        return picked;
    }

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
        float enter = float.NegativeInfinity;
        float leave = float.PositiveInfinity;
        for (int axis = 0; axis < 3; axis++)
        {
            float from = origin[axis];
            float along = direction[axis];
            if (MathF.Abs(along) < 1e-12f)
            {
                if (MathF.Abs(from) > 0.5f)
                {
                    return null;
                }

                continue;
            }

            float first = (-0.5f - from) / along;
            float second = (0.5f - from) / along;
            enter = MathF.Max(enter, MathF.Min(first, second));
            leave = MathF.Min(leave, MathF.Max(first, second));
        }

        return enter > leave || leave < 0f ? null : MathF.Max(enter, 0f);
    }
}
