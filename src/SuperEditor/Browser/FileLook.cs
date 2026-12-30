using System.Globalization;
using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor.Browser;

/// <summary>What each kind of file is called and drawn as.</summary>
internal static class FileLook
{
    /// <summary>What a kind is called, for one file and for the button that asks for them.</summary>
    public static (string One, string Many) NameOf(FileKind kind) => kind switch
    {
        FileKind.Folder => ("Folder", "Folders"),
        FileKind.Model => ("Model", "Models"),
        FileKind.Texture => ("Texture", "Textures"),
        FileKind.Sound => ("Sound", "Sounds"),
        FileKind.Scene => ("Scene", "Scenes"),
        FileKind.Prefab => ("Prefab", "Prefabs"),
        FileKind.Record => ("Record", "Records"),
        FileKind.Font => ("Font", "Fonts"),
        _ => ("File", "Files"),
    };

    /// <summary>A size to read at a glance, such as <c>12.5 KB</c>.</summary>
    public static string Size(long bytes) => bytes switch
    {
        1 => "1 byte",
        < 1024 => $"{bytes} bytes",
        < 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024f:0.#} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024f * 1024f):0.#} MB"),
    };

    /// <summary>A drawing of a kind of file in a square this big, in the kind's own colour.</summary>
    public static UiView Glyph(FileKind kind, float size) => new Canvas(draw => Draw(draw, kind, size, Ink(kind))).Frame(size, size);

    /// <summary>The colour of a kind of file.</summary>
    public static Color Ink(FileKind kind) => Color.Hex(kind switch
    {
        FileKind.Folder => "#C9A25B",
        FileKind.Model => "#6FA8DC",
        FileKind.Texture => "#7DBB7A",
        FileKind.Sound => "#D98C5F",
        FileKind.Scene => "#A78BDB",
        FileKind.Prefab => "#4FA3FF",
        FileKind.Record => "#5FB8B0",
        FileKind.Font => "#C77FA5",
        _ => "#8C9099",
    });

    private static void Draw(CanvasDrawing draw, FileKind kind, float size, Color ink)
    {
        // Every point is a part of the size, so a drawing is the same in a row and on the biggest tile.
        float line = MathF.Max(size * 0.05f, 1.2f);
        Vector2 At(float x, float y) => new(x * size, y * size);
        UiRect Box(float left, float top, float right, float bottom) => new(left * size, top * size, (right - left) * size, (bottom - top) * size);
        switch (kind)
        {
            case FileKind.Folder:
                draw.Rectangle(Box(0.06f, 0.18f, 0.46f, 0.4f), ink);
                draw.Rectangle(Box(0.06f, 0.3f, 0.94f, 0.84f), ink);
                break;
            case FileKind.Model:
                // A box seen from above its corner: the outline, and the three edges that meet in front.
                draw.Polyline([At(0.5f, 0.06f), At(0.9f, 0.27f), At(0.9f, 0.73f), At(0.5f, 0.94f), At(0.1f, 0.73f), At(0.1f, 0.27f), At(0.5f, 0.06f)], ink, line);
                draw.Line(At(0.5f, 0.5f), At(0.5f, 0.94f), ink, line);
                draw.Line(At(0.5f, 0.5f), At(0.1f, 0.27f), ink, line);
                draw.Line(At(0.5f, 0.5f), At(0.9f, 0.27f), ink, line);
                break;
            case FileKind.Texture:
                // A picture of a hill under the sun.
                Outline(draw, [At(0.08f, 0.14f), At(0.92f, 0.14f), At(0.92f, 0.86f), At(0.08f, 0.86f)], ink, line);
                draw.Circle(At(0.32f, 0.37f), size * 0.08f, ink);
                draw.Polyline([At(0.1f, 0.8f), At(0.38f, 0.56f), At(0.52f, 0.68f), At(0.7f, 0.46f), At(0.9f, 0.7f)], ink, line);
                break;
            case FileKind.Sound:
                foreach (var (x, tall) in (ReadOnlySpan<(float, float)>)[(0.12f, 0.12f), (0.31f, 0.3f), (0.5f, 0.42f), (0.69f, 0.22f), (0.88f, 0.1f)])
                {
                    draw.Line(At(x, 0.5f - tall), At(x, 0.5f + tall), ink, line * 1.6f);
                }

                break;
            case FileKind.Scene:
                // Three axes from one corner over a floor.
                draw.Line(At(0.5f, 0.56f), At(0.5f, 0.1f), ink, line);
                draw.Line(At(0.5f, 0.56f), At(0.08f, 0.78f), ink, line);
                draw.Line(At(0.5f, 0.56f), At(0.92f, 0.78f), ink, line);
                draw.Polyline([At(0.08f, 0.78f), At(0.5f, 0.96f), At(0.92f, 0.78f)], ink, line);
                break;
            case FileKind.Prefab:
                // Four diamonds that make one, as one thing of several parts.
                foreach (var (x, y) in (ReadOnlySpan<(float, float)>)[(0.5f, 0.22f), (0.78f, 0.5f), (0.5f, 0.78f), (0.22f, 0.5f)])
                {
                    Outline(draw, [At(x, y - 0.17f), At(x + 0.17f, y), At(x, y + 0.17f), At(x - 0.17f, y)], ink, line);
                }

                break;
            case FileKind.Record:
                Outline(draw, [At(0.18f, 0.08f), At(0.82f, 0.08f), At(0.82f, 0.92f), At(0.18f, 0.92f)], ink, line);
                foreach (float y in (ReadOnlySpan<float>)[0.32f, 0.5f, 0.68f])
                {
                    draw.Line(At(0.32f, y), At(0.68f, y), ink, line);
                }

                break;
            case FileKind.Font:
                draw.Polyline([At(0.12f, 0.88f), At(0.5f, 0.12f), At(0.88f, 0.88f)], ink, line * 1.3f);
                draw.Line(At(0.26f, 0.62f), At(0.74f, 0.62f), ink, line * 1.3f);
                break;
            default:
                Outline(draw, [At(0.18f, 0.08f), At(0.6f, 0.08f), At(0.82f, 0.3f), At(0.82f, 0.92f), At(0.18f, 0.92f)], ink, line);
                break;
        }
    }

    private static void Outline(CanvasDrawing draw, ReadOnlySpan<Vector2> corners, Color ink, float line)
    {
        draw.Polyline(corners, ink, line);
        draw.Line(corners[^1], corners[0], ink, line);
    }
}
