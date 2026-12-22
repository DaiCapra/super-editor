using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Play;

namespace SuperEditor;

/// <summary>What the title bar has at a point.</summary>
public enum TitleBarPart
{
    /// <summary>The point is under the title bar.</summary>
    None,

    /// <summary>The empty part, which moves the window.</summary>
    Handle,

    /// <summary>Play, Stop and Record, in the middle.</summary>
    Controls,

    /// <summary>The gear, which opens the settings window.</summary>
    Settings,
    Minimize,
    Maximize,
    Close,
}

/// <summary>
/// The editor's own title bar, in place of the system's: the title, the game's Play, Stop and Record in the middle,
/// the gear that opens the settings, and on Windows the buttons that minimize, maximize and close the window.
/// <see cref="WindowFrame"/> makes its empty part move the window.
/// </summary>
public sealed record TitleBar(string Title, WindowFrame Window, GamePlay Play, Action Close, Action Settings) : UiView
{
    public const float Height = 36f;
    public const float ButtonWidth = 46f;

    private const float GlyphSize = 10f;

    /// <summary>The gear is bigger than the other glyphs, as its teeth run together at their size.</summary>
    private const float GearSize = 14f;

    private static readonly Color CloseHover = Color.Hex("#C42B1C");

    /// <summary>
    /// What's at a point, in interface units from the window's top left corner. Windows asks before the interface sees
    /// the mouse, so this works from the sizes above and not from the views.
    /// </summary>
    public static TitleBarPart PartAt(float x, float y, float width)
    {
        if (y < 0f || y >= Height)
        {
            return TitleBarPart.None;
        }

        // The controls sit on the bar's middle whatever else is in it.
        if (MathF.Abs(x - width / 2f) <= PlayControls.Width / 2f)
        {
            return TitleBarPart.Controls;
        }

        float fromRight = width - x;
        return fromRight switch
        {
            <= ButtonWidth => TitleBarPart.Close,
            <= 2f * ButtonWidth => TitleBarPart.Maximize,
            <= 3f * ButtonWidth => TitleBarPart.Minimize,
            <= 4f * ButtonWidth => TitleBarPart.Settings,
            _ => TitleBarPart.Handle,
        };
    }

    protected override UiView Build()
    {
        bool maximized = Use(() => Window.Maximized);
        var row = new HStack(VerticalAlignment.Center, 0f)
        {
            new Text(Title).FontSize(12f).Foreground(Tone.Muted).Padding(12f, 0f),
            new Spacer(),
            CaptionButton("open-settings", "Settings", Settings, DrawGear, size: GearSize).Tooltip(Tip("Settings (Ctrl+,)")),
        };

        // Elsewhere the system's own frame stays, with its own buttons.
        if (WindowFrame.IsSupported)
        {
            row.Add(CaptionButton("minimize", "Minimize", Window.Minimize, DrawMinimize));
            row.Add(CaptionButton("maximize", maximized ? "Restore" : "Maximize", Window.ToggleMaximized, maximized ? DrawRestore : DrawMaximize));
            row.Add(CaptionButton("close", "Close", Close, DrawClose, CloseHover));
        }

        // Over the row and not in it, so they stay on the middle however wide the title and the buttons are.
        return row
            .Frame(height: Height, maxWidth: UiExtensions.Infinity)
            .Background(Environment.Theme.Colors.Surface)
            .Overlay(new PlayControls(Play), Alignment.Center)
            .Id("title-bar");
    }

    private UiView CaptionButton(string id, string name, Action click, Action<CanvasDrawing, Color> glyph, Color? hover = null, float size = GlyphSize)
    {
        var colors = Environment.Theme.Colors;
        return new Pressable(look =>
        {
            var fill = look.Hovered ? hover ?? colors.Hover : default;
            var ink = look.Hovered ? colors.Foreground : colors.MutedForeground;
            return new Canvas(draw => glyph(draw, ink))
                .Frame(size, size)
                .Frame(ButtonWidth, Height)
                .Background(look.Pressed ? fill.Mix(colors.Background, 0.25f) : fill);
        }, click)
        {
            Focusable = false,
        }
        .Semantics(UiRole.Button, name)
        .Id(id);
    }

    /// <summary>A tooltip that looks like the ones of <see cref="PlayControls"/>, which are in the same bar.</summary>
    private UiView Tip(string text)
    {
        var colors = Environment.Theme.Colors;
        return new Text(text)
            .FontSize(12f)
            .Foreground(colors.Foreground)
            .Padding(6f, 9f)
            .Background(colors.Surface)
            .Border(1f, colors.Border)
            .CornerRadius(5f);
    }

    /// <summary>
    /// A ring with eight teeth. None points straight up or across, as one that did would fall on the pixels otherwise
    /// than the ones between and look longer than they do.
    /// </summary>
    private static void DrawGear(CanvasDrawing draw, Color ink)
    {
        const int teeth = 8;
        const int sides = 24;
        const float ring = 3.9f;
        const float root = 4.6f;
        const float tip = 5.8f;
        var middle = new Vector2(GearSize / 2f);
        Span<Vector2> round = stackalloc Vector2[sides + 1];
        for (int i = 0; i <= sides; i++)
        {
            round[i] = middle + ring * Turned(i / (float)sides);
        }

        draw.Polyline(round, ink, 1.7f);
        for (int i = 0; i < teeth; i++)
        {
            var outwards = Turned((i + 0.5f) / teeth);
            draw.Line(middle + root * outwards, middle + tip * outwards, ink, 1.8f);
        }

        static Vector2 Turned(float turns) => new(MathF.Cos(turns * MathF.Tau), MathF.Sin(turns * MathF.Tau));
    }

    private static void DrawMinimize(CanvasDrawing draw, Color ink) =>
        draw.Rectangle(new UiRect(0f, 5f, GlyphSize, 1f), ink);

    private static void DrawMaximize(CanvasDrawing draw, Color ink) => Outline(draw, 0f, 0f, GlyphSize, ink);

    /// <summary>A window in front, and the top and right edges of the one behind it.</summary>
    private static void DrawRestore(CanvasDrawing draw, Color ink)
    {
        Outline(draw, 0f, 2f, 8f, ink);
        draw.Rectangle(new UiRect(2f, 0f, 8f, 1f), ink);
        draw.Rectangle(new UiRect(9f, 1f, 1f, 7f), ink);
    }

    private static void DrawClose(CanvasDrawing draw, Color ink)
    {
        const float near = 0.5f;
        const float far = GlyphSize - 0.5f;
        draw.Line(new Vector2(near, near), new Vector2(far, far), ink, 1.2f);
        draw.Line(new Vector2(far, near), new Vector2(near, far), ink, 1.2f);
    }

    private static void Outline(CanvasDrawing draw, float x, float y, float side, Color ink)
    {
        draw.Rectangle(new UiRect(x, y, side, 1f), ink);
        draw.Rectangle(new UiRect(x, y + side - 1f, side, 1f), ink);
        draw.Rectangle(new UiRect(x, y + 1f, 1f, side - 2f), ink);
        draw.Rectangle(new UiRect(x + side - 1f, y + 1f, 1f, side - 2f), ink);
    }
}
