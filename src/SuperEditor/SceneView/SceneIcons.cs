using System.Numerics;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>Draws the <see cref="ComponentIcon"/> of each placed entity that shows as one, facing the camera.</summary>
public static class SceneIcons
{
    /// <summary>
    /// The most icons that are drawn whole. When more are in view, that's those nearest to what the camera looks at, and the
    /// rest are dots: thousands of drawings would lie over each other, and take longer than a frame has.
    /// </summary>
    public const int Most = 400;

    /// <summary>How wide a dot is, in interface units. It's one line that's as long as it's thick, as each line costs time.</summary>
    private const float DotSize = 5f;

    private static readonly DebugLook Dot = new(Thickness: DotSize);

    /// <summary>
    /// Thin, so what's behind shows, and not on top: where the world is in front of it, an icon is only faint. The wider dark
    /// line under it makes it show on something bright.
    /// </summary>
    private static readonly DebugLook Line = new(Thickness: 1.6f);
    private static readonly DebugLook Under = new(Thickness: 3.4f);
    private static readonly Color UnderColor = new(0f, 0f, 0f, 0.35f);

    /// <summary>Draws the icons that are in view.</summary>
    /// <param name="screen">The size of the picture in interface units, which icons are sized against.</param>
    /// <param name="colorOf">The colour of an entity's icon in place of its own, such as for a selected one, or null for its own.</param>
    public static void Draw(DebugCanvas debug, in Camera camera, Vector2 screen, IReadOnlyList<PlacedEntity> placed, Func<PlacedEntity, Color?> colorOf)
    {
        if (screen.X <= 0f || screen.Y <= 0f)
        {
            return;
        }

        // Worked out once, as a scene can have thousands of them.
        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
        var up = Vector3.Cross(right, forward);
        float half = ComponentIcon.Size / 2f;
        float perDepth = 2f * MathF.Tan(camera.FieldOfView / 2f) / screen.Y;
        var shown = new List<(float Apart, int Index, float Unit)>();
        for (int i = 0; i < placed.Count; i++)
        {
            if (placed[i] is not { Look: PlacedLook.Icon } one)
            {
                continue;
            }

            var at = one.IconPlace;
            var from = at - camera.Position;
            float depth = Vector3.Dot(from, forward);
            float unit = camera.IsOrthographic ? camera.Size / screen.Y : perDepth * depth;
            if (depth <= 0f
                || MathF.Abs(Vector3.Dot(from, right)) > (screen.X / 2f + half) * unit
                || MathF.Abs(Vector3.Dot(from, up)) > (screen.Y / 2f + half) * unit)
            {
                continue;
            }

            shown.Add((Vector3.DistanceSquared(at, camera.Target), i, unit));
        }

        if (shown.Count > Most)
        {
            shown.Sort();
        }

        for (int i = 0; i < shown.Count; i++)
        {
            var one = placed[shown[i].Index];
            var icon = one.Icon!;
            var at = one.IconPlace;
            float unit = shown[i].Unit;
            var color = colorOf(one) ?? icon.Color;
            var (x, y) = (right * (half * unit), up * (half * unit));
            if (i >= Most)
            {
                var side = right * (DotSize / 2f * unit);
                debug.Line(at - side, at + side, color, Dot);
                continue;
            }

            foreach (var (start, end) in icon.Lines)
            {
                debug.Line(at + x * start.X + y * start.Y, at + x * end.X + y * end.Y, UnderColor, Under);
            }

            foreach (var (start, end) in icon.Lines)
            {
                debug.Line(at + x * start.X + y * start.Y, at + x * end.X + y * end.Y, color, Line);
            }
        }
    }
}
