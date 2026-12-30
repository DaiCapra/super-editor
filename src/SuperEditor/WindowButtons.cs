using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor;

/// <summary>
/// The buttons at the end of a title bar that minimize, maximize and close the window. They're drawn here to fall on whole
/// pixels as the system's do.
/// </summary>
internal sealed record WindowButtons(WindowFrame Window, Action Close) : UiView
{
    private const float GlyphSize = 10f;

    private static readonly Color CloseHover = Color.Hex("#C42B1C");

    protected override UiView Build()
    {
        bool maximized = Use(() => Window.Maximized);
        var colors = Environment.Theme.Colors;
        return new HStack(VerticalAlignment.Center, 0f)
        {
            Button("minimize", "Minimize", Window.Minimize, Drawn(DrawMinimize), colors),
            Button("maximize", maximized ? "Restore" : "Maximize", Window.ToggleMaximized, Drawn(maximized ? DrawRestore : DrawMaximize), colors),
            Button("close", "Close", Close, Drawn(DrawClose), colors, CloseHover),
        };
    }

    /// <summary>A button of a title bar, as tall as the bar.</summary>
    public static UiView Button(string id, string name, Action click, Func<Color, UiView> icon, ThemeColors colors, Color? hover = null) =>
        EditorLook.Clickable(look =>
        {
            var fill = look.Hovered ? hover ?? colors.Hover : default;
            var ink = look.Hovered ? colors.Foreground : colors.MutedForeground;
            return icon(ink)
                .Frame(TitleBar.ButtonWidth, TitleBar.Height)
                .Background(look.Pressed ? EditorLook.Pressed(fill, colors) : fill);
        }, click)
        .Semantics(UiRole.Button, name)
        .Id(id);

    private static Func<Color, UiView> Drawn(Action<CanvasDrawing, Color> glyph) =>
        ink => new Canvas(draw => glyph(draw, ink)).Frame(GlyphSize, GlyphSize);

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
