using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;
using SuperEditor.Logging;
using SuperEditor.Palette;
using SuperEditor.Play;
using SuperEditor.Properties;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor;

/// <summary>
/// The editor's window: the title bar along the top, the hierarchy of the open scene on the left, the scene view in
/// the middle, the selected entity's properties on the right, the log under those three when it shows, and the status
/// bar along the bottom. The settings window opens over everything between the two bars, and keeps the mouse and keys
/// from it while it's open. The command palette opens under the title bar over all of that, the settings window
/// included, and then the mouse and keys are the palette's.
/// </summary>
public sealed class EditorGame : IGame
{
    /// <summary>How many ticks pass between looks at the open scene's files for a change.</summary>
    private const int RefreshEvery = 15;

    /// <summary>How many ticks pass between looks at the folder for scenes that came or went.</summary>
    private const int NamesEvery = 120;

    private readonly GameDisplay _display;
    private readonly Input _input;
    private readonly SceneSession _session;
    private readonly GamePlay _play;
    private readonly SettingsWindowRunner _settingsRunner;
    private readonly CommandPaletteKeys _paletteKeys;
    private readonly WindowFrame _window;
    private UiView? _ui;

    /// <summary>
    /// The scale the setting last had, starting from the usual one, which Super starts with by itself. The interface's
    /// own may be another, such as one from the command line.
    /// </summary>
    private float _scale = 1f;

    /// <param name="settingsWindow">The settings window as it starts, such as open on a page. Without one it starts closed.</param>
    /// <param name="commands">What runs the editor's commands. Without one, it's the commands of the session's project.</param>
    /// <param name="panels">Which parts show as the editor starts. Without one, the log is put away.</param>
    /// <param name="palette">The command palette as it starts, such as open with a command in it. Without one it starts closed.</param>
    public EditorGame(
        GameDisplay display,
        Input input,
        InnerGames inner,
        SceneSession session,
        GamePlay play,
        UserData userData,
        SettingsWindowState? settingsWindow = null,
        ICommandRunner? commands = null,
        EditorPanels? panels = null,
        CommandPaletteState? palette = null)
    {
        _display = display;
        _input = input;
        _session = session;
        _play = play;
        Panels = panels ?? new EditorPanels();

        // What the editor, its commands, the build and the game say goes into one log, which the log panel shows.
        Commands = commands ?? EditorCommands.For(session, play.Log);
        Settings = SettingsStore.From(userData);
        SettingsWindow = settingsWindow ?? new SettingsWindowState();
        _settingsRunner = new SettingsWindowRunner(input, Settings, SettingsWindow);
        Palette = palette ?? new CommandPaletteState();
        _paletteKeys = new CommandPaletteKeys(input, Palette);
        _window = new WindowFrame(() => display.UiScale * display.PixelsPerPoint);
        Viewport = new SceneViewport(inner, input, display, session, Settings.Values, Commands, Panels);

        // Tab goes from one field of a form to the next, as anyone filling in three numbers expects.
        input.TabMovesFocus = true;

        // Set in here, it's the scale of the very first frame.
        FollowScale();
        FrameScene();
    }

    /// <summary>The scene view, for a test to look at.</summary>
    public SceneViewport Viewport { get; }

    /// <summary>The settings the editor runs with, for a test to look at and change.</summary>
    public SettingsStore Settings { get; }

    /// <summary>What the settings window has open, for a test to look at.</summary>
    public SettingsWindowState SettingsWindow { get; }

    /// <summary>What the command palette has open, for a test to look at.</summary>
    public CommandPaletteState Palette { get; }

    /// <summary>
    /// What runs the editor's commands, for a test to look at. Everything that changes the project's files is one,
    /// whoever asks for it.
    /// </summary>
    public ICommandRunner Commands { get; }

    /// <summary>Which parts show, for a test to look at and change.</summary>
    public EditorPanels Panels { get; }

    public void Update(GameTime time)
    {
        // Only a window someone sees has a size. A test or a screenshot has no frame to take over.
        if (_display.Size is not null)
        {
            _window.Attach();
        }

        if (time.Tick % RefreshEvery == 0)
        {
            _session.Refresh();
        }

        if (time.Tick % NamesEvery == 0)
        {
            _session.RefreshNames();
        }

        _play.Update();
        FollowScale();

        // The palette opens over the settings window too, so what's left of the keys after it is that window's.
        bool toPalette = _paletteKeys.Update(time);
        bool toSettings = _settingsRunner.Update(time, hasKeys: !toPalette);
        bool toScene = !toPalette && !toSettings;
        Viewport.Update(time, steer: toScene);

        // While something in the scene view is being dragged the keys are the drag's: Escape gives it up and does
        // nothing else.
        if (toScene && !Viewport.Moving)
        {
            UndoAndRedo();
            StepThroughHierarchy();
        }
    }

    /// <summary>
    /// The same views every frame: each part reads what it shows from the session or the settings, so a frame where
    /// nothing changed builds nothing. Nothing fills the window behind them, as that would take the mouse from the
    /// scene view.
    /// </summary>
    public UiView? Ui => _ui ??= new WheelSpeed(Settings, new VStack(HorizontalAlignment.Leading, 0f)
    {
        new TitleBar("Super Editor", _window, _play, _display.Quit, SettingsWindow.Toggle),
        new Divider(),
        new VStack(HorizontalAlignment.Leading, 0f)
        {
            new HStack(VerticalAlignment.Top, 0f)
            {
                new HierarchyPanel(_session),
                new Divider(),
                new SceneViewPane(Viewport, _session, _play),
                new Divider(),
                new PropertiesPanel(_session, Commands),
            }
            .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading),
            new LogPanel(_play.Log, Panels),
        }
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
        .Overlay(new SettingsOverlay(Settings, SettingsWindow, SettingsCatalog.Pages))
        .Overlay(new CommandPalette(Palette, Commands), Alignment.Top),
        new Divider(),
        new StatusBar(_session, _window, _play.Log, Panels),
    }
    .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
    .Theme(Theme.Dark));

    /// <summary>
    /// Looks at the whole scene again for a field of view the session didn't know of when it opened the scene, as that
    /// was before anyone's settings were read. For the angle the camera already has, it leaves the camera alone.
    /// </summary>
    private void FrameScene()
    {
        var camera = _session.Camera;
        float angle = float.DegreesToRadians(Settings.Values.FieldOfView);
        if (angle != camera.FieldOfView)
        {
            camera.FieldOfView = angle;
            _session.FrameAll();
        }
    }

    /// <summary>Takes the interface scale from the settings when that changes, and leaves one set elsewhere until then.</summary>
    private void FollowScale()
    {
        float scale = Settings.Values.InterfaceScale;
        if (scale != _scale)
        {
            _scale = scale;
            _display.UiScale = scale;
        }
    }

    /// <summary>
    /// Ctrl+Z takes back the last command and Ctrl+Y, or Ctrl+Shift+Z, does it again. Both are commands themselves, so
    /// a key does nothing an agent can't.
    /// </summary>
    private void UndoAndRedo()
    {
        if (!_input.Down(Key.LeftControl) && !_input.Down(Key.RightControl))
        {
            return;
        }

        bool shift = _input.Down(Key.LeftShift) || _input.Down(Key.RightShift);
        if (_input.Pressed(Key.Y) || (shift && _input.Pressed(Key.Z)))
        {
            Commands.Run("redo");
        }
        else if (_input.Pressed(Key.Z))
        {
            Commands.Run("undo");
        }
    }

    /// <summary>The arrow keys move through the hierarchy as they do through any tree.</summary>
    private void StepThroughHierarchy()
    {
        if (_input.Pressed(Key.Down))
        {
            _session.SelectRow(1);
        }
        else if (_input.Pressed(Key.Up))
        {
            _session.SelectRow(-1);
        }
        else if (_input.Pressed(Key.Right))
        {
            _session.OpenSelected();
        }
        else if (_input.Pressed(Key.Left))
        {
            _session.CloseSelected();
        }
        else if (_input.Pressed(Key.Escape))
        {
            _session.Select(null);
        }
    }
}
