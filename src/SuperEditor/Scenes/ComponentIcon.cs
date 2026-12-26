using System.Numerics;
using System.Text.Json;
using Super;

namespace SuperEditor.Scenes;

/// <summary>
/// What shows in the scene view for an entity with no model that has a certain component. It's drawn in a few lines, so
/// what's behind it still shows, and the same size on the screen from any distance.
/// </summary>
/// <param name="Component">The component's name in a scene file, such as <c>pointLight</c>.</param>
/// <param name="Lines">The drawing, in a square that goes from -1 to 1 both ways with y up.</param>
public sealed record ComponentIcon(string Component, Color Color, IReadOnlyList<(Vector2 From, Vector2 To)> Lines)
{
    /// <summary>How wide and tall an icon is on the screen, in interface units.</summary>
    public const float Size = 22f;

    /// <summary>
    /// The field that has the component's own place, counted from its entity. Such a component has a place on an entity
    /// with no transform too. Null for one that's just where its entity is.
    /// </summary>
    public string? Place { get; init; }

    /// <summary>Where the icon goes, counted from the entity that has these components.</summary>
    public Vector3 PlaceIn(IReadOnlyDictionary<string, JsonElement> components) =>
        Place is { } field && components.TryGetValue(Component, out var component) ? SceneTransform.Vector(component, field) ?? Vector3.Zero : Vector3.Zero;
}

/// <summary>
/// Every icon there is, the most telling first: an entity with several of these components shows the first of them. An
/// icon for another component is an entry here and nothing else. One that has none of them shows its three axes.
/// </summary>
public static class ComponentIcons
{
    private static readonly Color Light = Color.Hex("#FFD774");
    private static readonly Color View = Color.Hex("#A5C8FF");
    private static readonly Color Sound = Color.Hex("#96E3AE");
    private static readonly Color Effect = Color.Hex("#FFAC7D");
    private static readonly Color Solid = Color.Hex("#A8E695");
    private static readonly Color Other = Color.Hex("#D5D8DF");

    private static readonly (Vector2, Vector2)[] Camera =
    [
        .. Path(true, (-0.9f, -0.5f), (0.35f, -0.5f), (0.35f, 0.5f), (-0.9f, 0.5f)),
        .. Path(false, (0.35f, 0.15f), (0.9f, 0.5f), (0.9f, -0.5f), (0.35f, -0.15f)),
    ];

    private static readonly (Vector2, Vector2)[] Speaker =
    [
        .. Path(true, (-0.9f, -0.3f), (-0.55f, -0.3f), (-0.1f, -0.7f), (-0.1f, 0.7f), (-0.55f, 0.3f), (-0.9f, 0.3f)),
        .. Arc(-0.1f, 0f, 0.45f, -45f, 45f, 3),
        .. Arc(-0.1f, 0f, 0.9f, -45f, 45f, 5),
    ];

    private static readonly (Vector2, Vector2)[] Sparks =
    [
        .. Star(-0.2f, -0.2f, 0.75f),
        .. Path(false, (0.65f, 0.9f), (0.65f, 0.4f)),
        .. Path(false, (0.4f, 0.65f), (0.9f, 0.65f)),
    ];

    private static readonly (Vector2, Vector2)[] Rays =
        [.. new[] { -0.55f, 0f, 0.55f }.SelectMany(x => Path(false, (x * 0.8f, -0.2f), (x * 1.3f, -0.85f)))];

    public static IReadOnlyList<ComponentIcon> All { get; } =
    [
        new("camera", View, Camera) { Place = "position" },
        new("onRig", View, Camera),
        new("spawnPoint", Color.Hex("#83E6E2"),
        [
            .. Path(false, (-0.55f, -0.9f), (-0.55f, 0.9f), (0.75f, 0.45f), (-0.55f, 0f)),
            .. Path(false, (-0.85f, -0.9f), (-0.25f, -0.9f)),
        ]),
        new("sun", Light,
        [
            .. Arc(0f, 0f, 0.42f, 0f, 360f, 12),
            .. Enumerable.Range(0, 8).Select(ray => (On(0f, 0f, 0.65f, ray * 45f), On(0f, 0f, 0.95f, ray * 45f))),
        ]),
        new("spotLight", Light, [.. Path(true, (-0.25f, 0.85f), (0.25f, 0.85f), (0.6f, 0.1f), (-0.6f, 0.1f)), .. Rays]) { Place = "position" },
        new("pointLight", Light,
        [
            .. Arc(0f, 0.25f, 0.62f, -50f, 230f, 12),
            .. Path(false, (0.4f, -0.22f), (0.27f, -0.6f), (-0.27f, -0.6f), (-0.4f, -0.22f)),
            .. Path(false, (-0.2f, -0.88f), (0.2f, -0.88f)),
        ]) { Place = "position" },
        new("areaLight", Light, [.. Path(true, (-0.85f, 0.75f), (0.85f, 0.75f), (0.85f, 0.1f), (-0.85f, 0.1f)), .. Rays]) { Place = "position" },
        new("emitter", Effect, Sparks),
        new("burst", Effect, Sparks),
        new("sound", Sound, Speaker),
        new("ambience", Sound, Speaker),
        new("reverbZone", Sound, Speaker),
        new("ambienceZone", Sound, Speaker),
        new("decal", Other,
        [
            .. Path(true, (-0.75f, 0.75f), (0.75f, 0.75f), (0.75f, -0.25f), (0.25f, -0.75f), (-0.75f, -0.75f)),
            .. Path(false, (0.75f, -0.25f), (0.25f, -0.25f), (0.25f, -0.75f)),
        ]),
        new("fogVolume", Other, [.. new[] { 0.5f, 0f, -0.5f }.SelectMany(y => Path(false, (-0.9f, y - 0.1f), (-0.45f, y + 0.1f), (0f, y - 0.1f), (0.45f, y + 0.1f), (0.9f, y - 0.1f)))]),
        new("reflectionCapture", Other, [.. Arc(0f, 0f, 0.8f, 0f, 360f, 14), .. Arc(0f, 0f, 0.5f, 100f, 170f, 3)]),
        new("trigger", Solid,
        [
            .. new[] { (1f, 1f), (-1f, 1f), (-1f, -1f), (1f, -1f) }.SelectMany(corner =>
                Path(false, (0.8f * corner.Item1, 0.35f * corner.Item2), (0.8f * corner.Item1, 0.8f * corner.Item2), (0.35f * corner.Item1, 0.8f * corner.Item2))),
            .. Star(0f, 0f, 0.35f),
        ]),
        new("collider", Solid,
        [
            .. Path(true, (0f, 0.9f), (0.78f, 0.45f), (0.78f, -0.45f), (0f, -0.9f), (-0.78f, -0.45f), (-0.78f, 0.45f)),
            .. Path(false, (-0.78f, 0.45f), (0f, 0f), (0.78f, 0.45f)),
            .. Path(false, (0f, 0f), (0f, -0.9f)),
        ]),
    ];

    /// <summary>The icon of an entity with these components, or null when none of them has one.</summary>
    /// <param name="placed">Whether the entity has a place of its own. Without, only a component that has one shows.</param>
    public static ComponentIcon? Of(IReadOnlyDictionary<string, JsonElement> components, bool placed)
    {
        foreach (var icon in All)
        {
            if ((placed || icon.Place is not null) && components.ContainsKey(icon.Component))
            {
                return icon;
            }
        }

        return null;
    }

    /// <summary>Lines from each point to the next, and from the last back to the first for a closed one.</summary>
    private static IEnumerable<(Vector2 From, Vector2 To)> Path(bool closed, params (float X, float Y)[] points)
    {
        for (int i = 1; i < points.Length + (closed ? 1 : 0); i++)
        {
            var (from, to) = (points[i - 1], points[i % points.Length]);
            yield return (new Vector2(from.X, from.Y), new Vector2(to.X, to.Y));
        }
    }

    /// <summary>A piece of a circle between two angles in degrees, which are counted from the right and against the clock.</summary>
    private static IEnumerable<(Vector2 From, Vector2 To)> Arc(float x, float y, float radius, float from, float to, int pieces) =>
        Enumerable.Range(0, pieces).Select(i =>
            (On(x, y, radius, from + (to - from) * i / pieces), On(x, y, radius, from + (to - from) * (i + 1) / pieces)));

    /// <summary>A star with four points.</summary>
    private static IEnumerable<(Vector2 From, Vector2 To)> Star(float x, float y, float radius)
    {
        return Enumerable.Range(0, 8).Select(i => (On(x, y, Reach(i), i * 45f), On(x, y, Reach(i + 1), (i + 1) * 45f)));

        float Reach(int corner) => corner % 2 == 0 ? radius : radius * 0.35f;
    }

    private static Vector2 On(float x, float y, float radius, float degrees) =>
        new Vector2(x, y) + new Vector2(MathF.Cos(float.DegreesToRadians(degrees)), MathF.Sin(float.DegreesToRadians(degrees))) * radius;
}
