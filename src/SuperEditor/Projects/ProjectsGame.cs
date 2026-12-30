using System.Runtime.InteropServices;
using Super;
using Super.Ui;
using SuperEditor.Fonts;
using SuperEditor.Remembering;
using SuperEditor.Settings;

namespace SuperEditor.Projects;

/// <summary>
/// The window the editor starts with when it's given nothing to open: the projects that were opened before, and a button
/// that adds another. Opening one starts an editor on it and closes this window.
/// </summary>
public sealed class ProjectsGame : IGame
{
    /// <summary>The smallest the window's inside gets, in interface units.</summary>
    private const float SmallestWidth = 560f;
    private const float SmallestHeight = 360f;

    private readonly GameDisplay _display;
    private readonly Input _input;
    private readonly WindowFrame _window;
    private readonly SettingsStore _settings;
    private readonly ProjectClicks _clicks;
    private readonly FolderDialog _dialog;
    private readonly Graphics _graphics;

    /// <summary>How many frames a second there are at most while someone works in another program.</summary>
    private readonly int _backgroundFrames;
    private UiView? _ui;

    /// <param name="program">What starts the editor on a project. Without one, it's the program that runs.</param>
    /// <param name="dialog">What asks for a project's folder. Without one, it's Windows' dialog.</param>
    public ProjectsGame(GameDisplay display, Input input, Graphics graphics, UserData userData, EditorProgram? program = null, FolderDialog? dialog = null)
    {
        _dialog = dialog ?? new FolderDialog();
        _graphics = graphics;
        _backgroundFrames = graphics.Screen.UnfocusedMaxFramesPerSecond;
        _display = display;
        _input = input;
        var memory = new EditorMemory(userData);
        _settings = new SettingsStore(memory.Of<EditorSettings>("The settings"));
        Picker = new ProjectPicker(new ProjectList(memory.Of<KeptProjects>("The list of projects")), program ?? new EditorProgram(), Close);
        Picker.Refresh();
        _clicks = new ProjectClicks(Picker);
        _window = new WindowFrame(() => display.UiScale * display.PixelsPerPoint, ProjectsTitleBar.PartAt, hasGrip: false, SmallestWidth, SmallestHeight);
        if (_settings.Values.InterfaceScale != 1f)
        {
            display.UiScale = _settings.Values.InterfaceScale;
        }
    }

    /// <summary>The projects and the one that's selected, for a test to look at.</summary>
    public ProjectPicker Picker { get; }

    /// <summary>Whether the window was told to close, for a test to look at.</summary>
    public bool Closed { get; private set; }

    public UiView? Ui => _ui ??= new WheelSpeed(_settings, new VStack(HorizontalAlignment.Leading, 0f)
    {
        new ProjectsTitleBar(_window, Close),
        new Divider(),
        new ProjectsWindow(Picker, _clicks, FolderDialog.IsSupported ? Browse : null),
    }
    .Stretched()
    .Theme(EditorLook.Theme)
    .Font(EditorFonts.Body)
    .Animations(false));

    public void Update(GameTime time)
    {
        // Only a window someone sees has a size. A test or a screenshot has no frame to take over.
        if (_display.Size is not null)
        {
            _window.Attach();
        }

        _clicks.Follow(time);
        TakeFolder();
        Picker.Update();

        // A project can have been moved or renamed in the meantime.
        if (_input.Window.FocusGained)
        {
            Picker.Refresh();
        }

        if (_input.Pressed(Key.Down))
        {
            Picker.Step(1);
        }
        else if (_input.Pressed(Key.Up))
        {
            Picker.Step(-1);
        }
        else if (_input.Pressed(Key.Enter))
        {
            Picker.Open();
        }
    }

    /// <summary>
    /// Asks for a project's folder. The dialog has the focus then, but Windows has it wait for this window again and again
    /// as it opens, which answers once a frame, so the window keeps to its full speed until the dialog is closed.
    /// </summary>
    private void Browse()
    {
        _graphics.Screen.UnfocusedMaxFramesPerSecond = -1;
        _dialog.Show(_window.Handle);
    }

    /// <summary>Adds the folder that was picked in the dialog.</summary>
    private void TakeFolder()
    {
        try
        {
            if (_dialog.Take() is { } folder)
            {
                Picker.Add(folder);
            }
        }
        catch (COMException exception)
        {
            Picker.Refuse($"Windows couldn't show its folders: {exception.Message}");
        }

        if (!_dialog.IsOpen)
        {
            _graphics.Screen.UnfocusedMaxFramesPerSecond = _backgroundFrames;
        }
    }

    private void Close()
    {
        Closed = true;
        _display.Quit();
    }
}

/// <summary>Tells a double click on a project from a single one.</summary>
public sealed class ProjectClicks(ProjectPicker picker)
{
    /// <summary>The most ticks between the two clicks, at 60 a second.</summary>
    private const int DoubleClick = 24;

    private int _doubleClick = DoubleClick;
    private int _tick;
    private (string Folder, int Tick)? _clicked;

    public void Follow(GameTime time)
    {
        _tick++;
        _doubleClick = time.Scaled(DoubleClick);
    }

    /// <summary>Selects a project, and opens it when it was clicked just before too.</summary>
    public void Click(string folder)
    {
        bool again = _clicked is { } last && last.Folder == folder && _tick - last.Tick <= _doubleClick;
        _clicked = again ? null : (folder, _tick);
        picker.Select(folder);
        if (again)
        {
            picker.Open();
        }
    }
}
