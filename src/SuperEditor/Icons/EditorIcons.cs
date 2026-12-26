using Super;
using Super.Ui;

namespace SuperEditor.Icons;

/// <summary>
/// The icons Super has none of its own for. They're Lucide's, in the order <c>build-font.py</c> puts them in the font.
/// </summary>
public enum EditorIcon
{
    Settings,
    Play,
    Stop,
    Pause,
    Step,
    Record,

    /// <summary>A filled circle.</summary>
    Disc,

    /// <summary>The four corners of a frame round a ring.</summary>
    Focus,
    Globe,

    /// <summary>A ball that's filled on one side.</summary>
    HalfLit,
    Grid,

    /// <summary>A grid with a check in its corner.</summary>
    GridCheck,
    Magnet,
    Box,

    /// <summary>Three axes from one corner.</summary>
    Axes,
    Clapperboard,

    /// <summary>Four arrows from one point.</summary>
    Move,

    /// <summary>Two arrows that go round.</summary>
    Rotate,

    /// <summary>A box with an arrow out of its corner.</summary>
    Scale,

    /// <summary>An arrow down to a line.</summary>
    ToFloor,
}

/// <summary>
/// Shows an <see cref="EditorIcon"/>. They're the characters of a font that's built into the editor, so they're made for
/// the exact size they show at, and are as sharp as text is.
/// </summary>
internal static class EditorIcons
{
    private const string FontName = "icons.ttf";

    private static readonly GameFont Font = new Content(new FontFile()).Fonts.Font(FontName);

    /// <summary>An icon in a box this wide and tall.</summary>
    /// <param name="fill">An icon to show faintly behind it, if any.</param>
    public static UiView View(EditorIcon icon, float size, Color ink, EditorIcon? fill = null) => new Canvas(draw =>
    {
        var box = new UiRect(0f, 0f, size, size);
        if (fill is { } behind)
        {
            draw.Text(Character(behind), box, ink with { A = ink.A * 0.4f });
        }

        draw.Text(Character(icon), box, ink);
    })
    .Font(Font)
    .FontSize(size)
    .Frame(size, size);

    private static string Character(EditorIcon icon) => ((char)('A' + (int)icon)).ToString();

    /// <summary>The font, as Super reads a game's own fonts from its content.</summary>
    private sealed class FontFile : IContentFiles
    {
        public ContentKind? KindOf(string name) => name == FontName ? ContentKind.Data : null;

        public IReadOnlyList<string>? List(string folder) => null;

        public byte[] Read(string name)
        {
            using var stream = typeof(EditorIcons).Assembly.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException($"{name} isn't built into the editor.");
            byte[] bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
    }
}
