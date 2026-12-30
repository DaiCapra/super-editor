using Super;
using Super.Ui;
using SuperEditor.Browser;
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

    /// <summary>The folder at the start, which goes back to the projects window.</summary>
    Projects,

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
/// The editor's own title bar, in place of the system's: the folder that goes back to the projects, the title, the open scene's name, the game's Play, Stop and
/// the rest of <see cref="PlayControls"/> in the middle, the menu of the panels, the gear that opens the settings, and on Windows the buttons
/// that minimize, maximize and close the window. <see cref="WindowFrame"/> makes its empty part move the window.
/// </summary>
public sealed record TitleBar(string Title, SceneSession Session, WindowFrame Window, GamePlay Play, EditorPanels Panels, Action Close, Action Projects, Action Settings, Action ToggleSound, EditorSettings Values) : UiView
{
    public const float Height = 36f;
    public const float ButtonWidth = 46f;

    /// <summary>How wide the place of the panels' menu is.</summary>
    public const float PanelsWidth = 92f;

    /// <summary>The id of the open scene's name.</summary>
    public const string SceneNameId = "scene-name";

    /// <summary>The id of the place of the panels' menu.</summary>
    public const string PanelsPlaceId = "panels-place";

    /// <summary>The gear is bigger than the window's own buttons, as its teeth run together at their size.</summary>
    private const float GearSize = 16f;

    private const float FolderSize = 15f;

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

        if (x < ButtonWidth)
        {
            return TitleBarPart.Projects;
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
        string? scene = Use(() => Session.Name);
        string? keys = Use(() => Shortcuts.Settings.In(Values))?.ToString();
        string? projects = Use(() => Shortcuts.Projects.In(Values))?.ToString();
        var colors = Environment.Theme.Colors;
        var row = new HStack(VerticalAlignment.Center, 0f)
        {
            WindowButtons.Button("open-projects", "Projects", Projects, _ => FileLook.Glyph(FileKind.Folder, FolderSize), colors).Tooltip(EditorLook.Tip("Projects", colors, keys: projects)),
            EditorLook.Note(Title).Padding(0f, 12f, 0f, 0f),
            scene is null ? null : new Text(scene).FontSize(13f).Foreground(Environment.Theme.Colors.Foreground).LineLimit(1).Id(SceneNameId),
            new Spacer(),
            new PanelsMenu(Panels).Frame(PanelsWidth, Height).Id(PanelsPlaceId),
            WindowButtons.Button("open-settings", "Settings", Settings, ink => EditorIcons.View(EditorIcon.Settings, GearSize, ink), colors).Tooltip(EditorLook.Tip("Settings", colors, keys: keys)),
        };

        // Elsewhere the system's own frame stays, with its own buttons.
        if (WindowFrame.IsSupported)
        {
            row.Add(new WindowButtons(Window, Close));
        }

        // Over the row and not in it, so they stay on the middle however wide the title and the buttons are.
        return row
            .Frame(height: Height, maxWidth: UiExtensions.Infinity)
            .Background(Environment.Theme.Colors.Surface)
            .Overlay(new PlayControls(Play, Values, ToggleSound), Alignment.Center)
            .Id("title-bar");
    }
}
