using Super;
using Super.Ui;
using SuperEditor.Hierarchy;
using SuperEditor.Play;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor;

/// <summary>
/// The editor's window: the title bar along the top, the hierarchy of the open scene on the left, the scene view in
/// the rest, and the status bar along the bottom. The settings window opens over the hierarchy and the scene view, and
/// keeps the mouse and keys from both while it's open.
/// </summary>
public sealed class EditorGame : IGame
{
    /// <summary>How many ticks pass between looks at the open scene's files for a change.</summary>
    private const int RefreshEvery = 15;

    /// <summary>How many ticks pass between looks at the folder for scenes that came or went.</summary>
    private const int NamesEvery = 120;

    /// <summary>How many ticks pass between saves of the settings while their window is open.</summary>
    private const int SaveEvery = 30;

    private readonly GameDisplay _display;
    private readonly Input _input;
    private readonly SceneSession _session;
    private readonly GamePlay _play;
    private readonly SettingsStore _settings;
    private readonly SettingsWindowState _settingsWindow;
    private readonly WindowFrame _window;
    private readonly SceneViewport _viewport;
    private UiView? _ui;

    /// <summary>The scale the setting last had. The interface's own may be another, such as one from the command line.</summary>
    private float _scale;

    /// <summary>Whether the settings window was open when the last tick ended.</summary>
    private bool _settingsWereOpen;

    /// <summary>Whether the last save of the settings failed, so that one failing after another is said only once.</summary>
    private bool _saveFailed;

    /// <param name="settingsWindow">The settings window as it starts, such as open on a page. Without one it starts closed.</param>
    public EditorGame(
        GameDisplay display,
        Input input,
        InnerGames inner,
        SceneSession session,
        GamePlay play,
        UserData userData,
        SettingsWindowState? settingsWindow = null)
    {
        _display = display;
        _input = input;
        _session = session;
        _play = play;
        _settings = SettingsStore.From(userData);
        _settingsWindow = settingsWindow ?? new SettingsWindowState();
        _window = new WindowFrame(() => display.UiScale * display.PixelsPerPoint);
        _viewport = new SceneViewport(inner, input, display, session, _settings.Values);

        // Set in here, it's the scale of the very first frame. The usual one is what Super starts with by itself.
        _scale = _settings.Values.InterfaceScale;
        if (_scale != 1f)
        {
            display.UiScale = _scale;
        }

        FrameScene(_settings.Values.FieldOfView);
    }

    /// <summary>The scene view, for a test to look at.</summary>
    public SceneViewport Viewport => _viewport;

    /// <summary>The settings the editor runs with, for a test to look at and change.</summary>
    public SettingsStore Settings => _settings;

    /// <summary>What the settings window has open, for a test to look at.</summary>
    public SettingsWindowState SettingsWindow => _settingsWindow;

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
        bool toScene = !UpdateSettingsWindow(time);
        _viewport.Update(time, steer: toScene);
        if (toScene)
        {
            StepThroughHierarchy();
        }
    }

    /// <summary>
    /// The same views every frame: each part reads what it shows from the session or the settings, so a frame where
    /// nothing changed builds nothing. Nothing fills the window behind them, as that would take the mouse from the
    /// scene view.
    /// </summary>
    public UiView? Ui => _ui ??= new WheelSpeed(_settings, new VStack(HorizontalAlignment.Leading, 0f)
    {
        new TitleBar("Super Editor", _window, _play, _display.Quit, _settingsWindow.Toggle),
        new Divider(),
        new HStack(VerticalAlignment.Top, 0f)
        {
            new HierarchyPanel(_session),
            new Divider(),
            new SceneViewPane(_viewport, _session, _play),
        }
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
        .Overlay(new SettingsOverlay(_settings, _settingsWindow, SettingsCatalog.Pages)),
        new Divider(),
        new StatusBar(_session, _play, _window),
    }
    .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
    .Theme(Theme.Dark));

    /// <summary>
    /// Looks at the whole scene again for a field of view the session didn't know of when it opened the scene, as that
    /// was before anyone's settings were read. For the angle the camera already has, it leaves the camera alone.
    /// </summary>
    private void FrameScene(float degrees)
    {
        var camera = _session.Camera;
        float angle = degrees * MathF.PI / 180f;
        if (angle == camera.FieldOfView)
        {
            return;
        }

        camera.FieldOfView = angle;
        if (ScenePlacement.Bounds(_session.Placed, _ => true) is { } all)
        {
            camera.Frame(all.Center, all.Radius);
        }
    }

    /// <summary>Takes the interface scale from the settings when that changes, and leaves one set elsewhere until then.</summary>
    private void FollowScale()
    {
        float scale = _settings.Values.InterfaceScale;
        if (scale != _scale)
        {
            _scale = scale;
            _display.UiScale = scale;
        }
    }

    /// <summary>
    /// Opens and closes the settings window with its keys, saves what was changed in it, and says whether this tick's
    /// mouse and keys are the window's. The tick that opens or closes it is the window's too, so the Escape that closes
    /// it does nothing else.
    /// </summary>
    private bool UpdateSettingsWindow(GameTime time)
    {
        // Its buttons and a click beside it work before this, so by now it may be closed already.
        bool was = _settingsWereOpen || _settingsWindow.Open;
        if (_input.Pressed(Key.Comma) && (_input.Down(Key.LeftControl) || _input.Down(Key.RightControl)))
        {
            _settingsWindow.Toggle();
        }
        else if (_settingsWindow.Open && _input.Pressed(Key.Escape))
        {
            _settingsWindow.Close();
        }

        // Saving while it's open too keeps a change when the editor is quit with the window still open.
        bool open = _settingsWindow.Open;
        bool closed = was && !open;
        if (closed || (open && time.Tick % SaveEvery == 0))
        {
            SaveSettings();
        }

        _settingsWereOpen = open;
        return was || open;
    }

    /// <summary>
    /// Keeps the settings for the next run. A disk that's full or a file that's locked is no reason to lose the editor,
    /// so that's only said, and once, as the next save tries again and may be half a second away.
    /// </summary>
    private void SaveSettings()
    {
        try
        {
            _settings.Save();
            _saveFailed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!_saveFailed)
            {
                Console.Error.WriteLine($"The settings couldn't be saved: {e.Message}");
            }

            _saveFailed = true;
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
