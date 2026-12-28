using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Docking;
using SuperEditor.Icons;
using SuperEditor.Keyboard;
using SuperEditor.Play;
using SuperEditor.Settings;

namespace SuperEditor;

/// <summary>What the title bar has at a point.</summary>
public enum TitleBarPart
{
    /// <summary>The point is under the title bar.</summary>
    None,

    /// <summary>The empty part, which moves the window.</summary>
    Handle,

    /// <summary>Play, Stop, Pause, Step, Record and the sound, in the middle.</summary>
    Controls,

    /// <summary>The menu that shows and puts away the panels.</summary>
    Panels,

    /// <summary>The gear, which opens the settings window.</summary>
    Settings,
    Minimize,
    Maximize,
    Close,
}

/// <summary>
/// The editor's own title bar, in place of the system's: the title, the open scene's name, the game's Play, Stop and
/// the rest of <see cref="PlayControls"/> in the middle, the menu of the panels, the gear that opens the settings, and on Windows the buttons
/// that minimize, maximize and close the window. <see cref="WindowFrame"/> makes its empty part move the window.
/// </summary>
public sealed record TitleBar(string Title, SceneSession Session, WindowFrame Window, GamePlay Play, EditorPanels Panels, Action Close, Action Settings, Action ToggleSound, EditorSettings Values) : UiView
{
    public const float Height = 36f;
    public const float ButtonWidth = 46f;

    /// <summary>How wide the place of the panels' menu is.</summary>
    public const float PanelsWidth = 92f;

    /// <summary>The id of the open scene's name.</summary>
    public const string SceneNameId = "scene-name";

    /// <summary>The id of the place of the panels' menu.</summary>
    public const string PanelsPlaceId = "panels-place";

    private const float GlyphSize = 10f;

    /// <summary>The gear is bigger than the window's own buttons, as its teeth run together at their size.</summary>
    private const float GearSize = 16f;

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

        return (width - x) switch
        {
            <= ButtonWidth => TitleBarPart.Close,
            <= 2f * ButtonWidth => TitleBarPart.Maximize,
            <= 3f * ButtonWidth => TitleBarPart.Minimize,
            <= 4f * ButtonWidth => TitleBarPart.Settings,
            <= 4f * ButtonWidth + PanelsWidth => TitleBarPart.Panels,
            _ => TitleBarPart.Handle,
        };
    }

    protected override UiView Build()
    {
        bool maximized = Use(() => Window.Maximized);
        string? scene = Use(() => Session.Name);
        string? keys = Use(() => Shortcuts.Settings.In(Values))?.ToString();
        var row = new HStack(VerticalAlignment.Center, 0f)
        {
            EditorLook.Note(Title).Padding(12f, 0f),
            scene is null ? null : new Text(scene).FontSize(13f).Foreground(Environment.Theme.Colors.Foreground).LineLimit(1).Id(SceneNameId),
            new Spacer(),
            new PanelsMenu(Panels).Frame(PanelsWidth, Height).Id(PanelsPlaceId),
            CaptionButton("open-settings", "Settings", Settings, ink => EditorIcons.View(EditorIcon.Settings, GearSize, ink)).Tooltip(EditorLook.Tip("Settings", Environment.Theme.Colors, keys: keys)),
        };

        // Elsewhere the system's own frame stays, with its own buttons.
        if (WindowFrame.IsSupported)
        {
            row.Add(CaptionButton("minimize", "Minimize", Window.Minimize, Drawn(DrawMinimize)));
            row.Add(CaptionButton("maximize", maximized ? "Restore" : "Maximize", Window.ToggleMaximized, Drawn(maximized ? DrawRestore : DrawMaximize)));
            row.Add(CaptionButton("close", "Close", Close, Drawn(DrawClose), CloseHover));
        }

        // Over the row and not in it, so they stay on the middle however wide the title and the buttons are.
        return row
            .Frame(height: Height, maxWidth: UiExtensions.Infinity)
            .Background(Environment.Theme.Colors.Surface)
            .Overlay(new PlayControls(Play, Values, ToggleSound), Alignment.Center)
            .Id("title-bar");
    }

    private UiView CaptionButton(string id, string name, Action click, Func<Color, UiView> icon, Color? hover = null)
    {
        var colors = Environment.Theme.Colors;
        return EditorLook.Clickable(look =>
        {
            var fill = look.Hovered ? hover ?? colors.Hover : default;
            var ink = look.Hovered ? colors.Foreground : colors.MutedForeground;
            return icon(ink)
                .Frame(ButtonWidth, Height)
                .Background(look.Pressed ? EditorLook.Pressed(fill, colors) : fill);
        }, click)
        .Semantics(UiRole.Button, name)
        .Id(id);
    }

    /// <summary>One of the window's own buttons, which are drawn here to fall on whole pixels as the system's do.</summary>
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
