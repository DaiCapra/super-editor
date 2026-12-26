using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Live;
using SuperEditor.Logging;
using SuperEditor.Palette;
using SuperEditor.Play;
using SuperEditor.Plugins;
using SuperEditor.Properties;
using SuperEditor.Records;
using SuperEditor.Remembering;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor;

/// <summary>
/// The editor's window: the title bar along the top, the hierarchy of the open scene on the left, the scene view in
/// the middle, the selected entity's properties on the right, the log or the problems under those three when they show, and the status bar along the bottom.
/// While the records show, it's their list on the left, a catalog as a table in the middle and the form on the right.
/// While the project's files show, it's the tree of folders on the left, what's in one in the middle and what there is to
/// know about a file on the right, which for a record is its form. While the running game shows, its entities are on the left, the scene view in the middle is of those, and the components of the selected one are on the right. The settings window opens over everything between the two bars, and keeps the mouse and keys
/// from it while it's open. The command palette opens under the title bar over all of that, the settings window
/// included, and then the mouse and keys are the palette's.
/// </summary>
public sealed class EditorGame : IGame
{
    /// <summary>How many ticks pass between looks at the open scene's files for a change.</summary>
    private const int RefreshEvery = 15;

    /// <summary>
    /// The most frames a second while they don't wait for the display. It's the ticks a second the editor is started
    /// with, as nothing moves between two ticks, so more frames would show nothing new.
    /// </summary>
    public const int FramesWithoutVsync = 120;

    /// <summary>How many ticks pass between looks at the folder for scenes that came or went.</summary>
    private const int NamesEvery = 120;

    private readonly GameDisplay _display;
    private readonly Input _input;
    private readonly Graphics _graphics;
    private readonly SceneSession _session;
    private readonly GamePlay _play;
    private readonly SettingsWindowRunner _settingsRunner;
    private readonly CommandPaletteKeys _paletteKeys;
    private readonly HierarchyEdits _hierarchyEdits;
    private readonly HierarchyKeys _hierarchyKeys;
    private readonly HierarchyClicks _hierarchyClicks;
    private readonly ComponentSubject _components;
    private readonly SelectionSubject _selected;
    private readonly FieldEdits _componentEdits;
    private readonly LiveEdits _liveComponents;
    private readonly FieldEdits _liveEdits;
    private readonly FieldEdits _recordEdits;
    private readonly RecordSession _fileRecords;
    private readonly FileForm _fileForm;
    private readonly FieldEdits _fileEdits;
    private readonly FieldPluginBuild _pluginBuild;
    private bool _pluginsWait;
    private readonly bool _pluginsLoaded;
    private readonly CatalogTable _table;
    private readonly RecordNames _recordNames;
    private readonly RecordClicks _recordClicks;
    private readonly RecordKeys _recordKeys;
    private readonly BrowserKeys _browserKeys;
    private readonly SchemaWatch _schemas;
    private readonly WindowFrame _window;
    private UiView? _ui;

    /// <summary>
    /// The scale the setting last had, starting from the usual one, which Super starts with by itself. The interface's
    /// own may be another, such as one from the command line.
    /// </summary>
    private float _scale = 1f;

    /// <param name="settingsWindow">The settings window as it starts, such as open on a page. Without one it starts closed.</param>
    /// <param name="commands">What runs the editor's commands. Without one, it's the commands of the session's project.</param>
    /// <param name="panels">Which parts show as the editor starts. Without one, they're as the last run left them.</param>
    /// <param name="palette">The command palette as it starts, such as open with a command in it. Without one it starts closed.</param>
    /// <param name="records">The project's records as they start, such as with one selected. Without one, the open scene shows.</param>
    /// <param name="check">What checks the content of the game. Without one, it's a check of the game that's played.</param>
    /// <param name="drawing">How the scene view draws as it starts. Without one, it's as the last run left it.</param>
    /// <param name="files">The content browser as it starts, such as open on a folder. Without one it looks as the last run left it, and the open scene shows.</param>
    public EditorGame(
        GameDisplay display,
        Input input,
        InnerGames inner,
        Graphics graphics,
        SceneSession session,
        GamePlay play,
        UserData userData,
        Content content,
        Audio audio,
        SettingsWindowState? settingsWindow = null,
        ICommandRunner? commands = null,
        EditorPanels? panels = null,
        CommandPaletteState? palette = null,
        RecordSession? records = null,
        ContentCheck? check = null,
        SceneDrawing? drawing = null,
        ContentBrowser? files = null)
    {
        _display = display;
        _input = input;
        _graphics = graphics;
        _session = session;
        _play = play;
        Memory = new EditorMemory(userData);
        Panels = panels ?? new EditorPanels(Memory.Of<OpenPanels>("The open panels"));

        // What the editor, its commands, the build and the game say goes into one log, which the log panel shows.
        Check = check ?? new ContentCheck(play, session);
        _schemas = new SchemaWatch(play, Check);
        Records = records ?? new RecordSession(session, Check);
        Files = files ?? new ContentBrowser(session, Records, Memory.Of<KeptBrowser>("How the files show"));
        Live = new LiveView(play.Live, Records, session);
        Commands = commands ?? new EditorCommands(session, play.Log, game: Check, records: Records.Folder, running: play.Live,
            view: new EditorView(session, ShowScene, ShowSceneView));
        Moves = new LiveMoves(Live, session, Commands);
        Settings = new SettingsStore(Memory.Of<EditorSettings>("The settings"));
        SettingsWindow = settingsWindow ?? new SettingsWindowState();
        _settingsRunner = new SettingsWindowRunner(input, SettingsWindow);
        Palette = palette ?? new CommandPaletteState();
        Palette.Things = new QuickOpen(Files, new SideTabs(Records, Live, Files));
        Thumbnails = new Thumbnails(session, Records, play, content);
        Preview = new FilePreview(Files, play, inner, content, audio);
        _paletteKeys = new CommandPaletteKeys(input, Palette);
        _hierarchyEdits = new HierarchyEdits(session, Commands, Settings.Values);
        _hierarchyKeys = new HierarchyKeys(input, session, _hierarchyEdits);
        _hierarchyClicks = new HierarchyClicks(input, session);
        // Field editors that were never built are loaded once they are, or in the first tick when nothing builds them.
        _pluginBuild = new FieldPluginBuild(play);
        _pluginsWait = FieldPluginBuild.IsStale(play.Profile);
        _pluginsLoaded = !_pluginsWait || File.Exists(play.Profile!.FieldEditorAssembly(GameBuild.Configuration));
        var editors = _pluginsLoaded ? FieldPlugins.Load(play.Profile, play.Log) : FieldEditors.Own;
        var folds = Folds(Memory, session);
        var models = new ModelPreview(inner, play);
        _recordEdits = new FieldEdits(Records, Commands, folds) { Editors = editors, Preview = models };
        _fileRecords = new RecordSession(session, Check, Records.Folder);
        _fileForm = new FileForm(Files, _fileRecords);
        _fileEdits = new FieldEdits(_fileRecords, Commands, folds) { Editors = editors, Preview = models };
        _components = new ComponentSubject(session, _hierarchyEdits, Records.Folder, Check);
        _selected = new SelectionSubject(session, _components);
        _componentEdits = new FieldEdits(_selected, Commands, folds) { Editors = editors, Preview = models };
        _liveComponents = new LiveEdits(Live, Moves);
        _liveEdits = new FieldEdits(_liveComponents, _liveComponents);
        _table = new CatalogTable(Records, _recordEdits);
        _recordNames = new RecordNames(Records, Commands);
        _recordClicks = new RecordClicks(input, Records, _recordNames);
        _recordKeys = new RecordKeys(input, Records, _recordNames, _table);
        _browserKeys = new BrowserKeys(input, Files, Preview);
        _window = new WindowFrame(() => display.UiScale * display.PixelsPerPoint);
        drawing ??= new SceneDrawing(Memory.Of<KeptDrawing>("How the scene view draws"));
        Viewport = new SceneViewport(inner, input, display, session, Settings.Values, Commands, Panels, drawing, play, Settings.Change, Records.Folder,
            new SceneSources(session, Commands, Moves));

        // Tab goes from one field of a form to the next, as anyone filling in three numbers expects.
        input.TabMovesFocus = true;

        // Set in here, it's the scale of the very first frame.
        FollowScale();
        FollowPacing();
        FrameScene();
    }

    /// <summary>The scene view, for a test to look at.</summary>
    public SceneViewport Viewport { get; }

    /// <summary>What the editor remembers between runs, such as the settings and what was open, for a test to look at.</summary>
    public EditorMemory Memory { get; }

    /// <summary>The settings the editor runs with, for a test to look at and change.</summary>
    public SettingsStore Settings { get; }

    /// <summary>What the settings window has open, for a test to look at.</summary>
    public SettingsWindowState SettingsWindow { get; }

    /// <summary>What the command palette has open, for a test to look at.</summary>
    public CommandPaletteState Palette { get; }

    /// <summary>The project's records, for a test to look at.</summary>
    public RecordSession Records { get; }

    /// <summary>The project's files, for a test to look at.</summary>
    public ContentBrowser Files { get; }

    /// <summary>The small pictures of the project's files, for a test to look at.</summary>
    public Thumbnails Thumbnails { get; }

    /// <summary>What shows of the selected file itself, for a test to look at.</summary>
    public FilePreview Preview { get; }

    /// <summary>What shows of the running game's inside, for a test to look at.</summary>
    public LiveView Live { get; }

    /// <summary>What moves the running game's entities, for a test to look at.</summary>
    public LiveMoves Moves { get; }

    /// <summary>What checks the content of the project's game, for a test to look at.</summary>
    public ContentCheck Check { get; }

    /// <summary>
    /// What runs the editor's commands, for a test to look at. Everything that changes the project's files is one,
    /// whoever asks for it.
    /// </summary>
    public ICommandRunner Commands { get; }

    /// <summary>Which parts show, for a test to look at and change.</summary>
    public EditorPanels Panels { get; }

    /// <summary>
    /// Has a project's own field editors built when their code is newer than they are, and loads them once that's done.
    /// Only a window that someone sees builds them. Anything else, such as a screenshot, uses what's there.
    /// </summary>
    private void BuildFieldEditors()
    {
        bool load = _pluginBuild.Update();
        if (_pluginsWait)
        {
            _pluginsWait = false;
            // With no build, what's there is loaded now if it wasn't at the start, which says what's missing.
            load = !(_display.Size is not null && _pluginBuild.Start()) && !_pluginsLoaded;
        }

        if (load)
        {
            _recordEdits.Editors = _fileEdits.Editors = _componentEdits.Editors = FieldPlugins.Load(_play.Profile, _play.Log);
        }
    }

    public void Update(GameTime time)
    {
        // Only a window someone sees has a size. A test or a screenshot has no frame to take over.
        if (_display.Size is not null)
        {
            _window.Attach();
        }

        if (time.IsEvery(RefreshEvery))
        {
            _session.Refresh();
            _components.Refresh();
            Records.Refresh();
            _fileRecords.Refresh();
            Check.Refresh();
        }

        if (time.IsEvery(NamesEvery))
        {
            _session.RefreshNames();
            Records.RefreshNames();
            _fileRecords.RefreshNames();
            Files.Refresh();
        }

        _play.Update();
        BuildFieldEditors();
        _schemas.Update(awake: _display.Size is not null && _input.Window.HasFocus && Settings.Values.RefreshSchemas);
        if (Check.Update() && Check.Problems.Count > 0 && !Check.ByItself)
        {
            Panels.ShowProblems(true);
        }

        FollowScale();
        FollowPacing();

        // The palette opens over the settings window too, so what's left of the keys after it is that window's.
        bool taken = _paletteKeys.Update(time);
        taken |= _settingsRunner.Update(hasKeys: !taken);
        bool toScene = !taken && !_hierarchyEdits.TakesKeys(_input) && !_recordNames.TakesKeys(_input) && !_recordEdits.TakesKeys(_input) && !_fileEdits.TakesKeys(_input) && !_componentEdits.TakesKeys(_input) && !_liveEdits.TakesKeys(_input);
        Viewport.Update(time, steer: toScene && !Records.Showing && !Files.Showing);
        Thumbnails.Update();
        Preview.Update();
        Files.Width = ContentGridPanel.RoomIn(Viewport.Pane.Width);

        // While something in the scene view is being dragged the keys are the drag's: Escape gives it up and does
        // nothing else.
        if (toScene && !Viewport.Dragging)
        {
            UndoAndRedo();
            if (Files.Showing)
            {
                _browserKeys.Update();
            }
            else if (Records.Showing)
            {
                _recordKeys.Update();
            }
            else if (!Live.Showing)
            {
                _hierarchyKeys.Update();
            }
            else if (_input.Ctrl() && _input.Pressed(Key.G))
            {
                Viewport.Sources.Live?.Snap(SnapGrid.StepOf(Settings.Values));
            }
        }

        FollowWhatShows(time);
    }

    /// <summary>
    /// What <c>--script</c> can play: <c>orbit</c> turns the scene view's camera round its pivot for ten seconds, such
    /// as for <c>--profile</c> to measure what a frame of a moving scene costs, and <c>box</c> holds a selection box over
    /// the view, such as for a screenshot of it.
    /// </summary>
    public IReadOnlyDictionary<string, InputScript> Scripts => new Dictionary<string, InputScript>
    {
        ["orbit"] = Orbit(),
        ["box"] = BoxDrag(),
    };

    /// <summary>A box dragged over the middle of the scene view and held there.</summary>
    private static InputScript BoxDrag() => new InputScript()
        .Wait(5)
        .MoveMouse(ui => ui.ScreenMiddle("scene-view") - new Vector2(260f, 160f)).Wait(1)
        .Hold(MouseButton.Left).Wait(1)
        .MoveMouse(ui => ui.ScreenMiddle("scene-view") + new Vector2(220f, 150f)).Wait(1);

    private static InputScript Orbit()
    {
        const int ticks = 600;
        const float pixelsATick = 4f;
        // The view has no place before the interface is first laid out.
        var script = new InputScript().Wait(5).MoveMouse(ui => ui.ScreenMiddle("scene-view")).Wait(2).Hold(Key.LeftAlt).Hold(MouseButton.Left).Wait(1);
        for (int i = 1; i <= ticks; i++)
        {
            float along = i * pixelsATick;
            script = script.MoveMouse(ui => ui.ScreenMiddle("scene-view") + new Vector2(along, 0f)).Wait(1);
        }

        return script.Release(MouseButton.Left).Release(Key.LeftAlt);
    }

    /// <summary>
    /// The same views every frame: each part reads what it shows from the session or the settings, so a frame where
    /// nothing changed builds nothing. Nothing fills the window behind them, as that would take the mouse from the
    /// scene view.
    /// </summary>
    public UiView? Ui => _ui ??= Window(new SideTabs(Records, Live, Files));

    private WheelSpeed Window(SideTabs tabs) => new(Settings, new VStack(HorizontalAlignment.Leading, 0f)
    {
        new TitleBar("Super Editor", _session, _window, _play, _display.Quit, SettingsWindow.Toggle),
        new Divider(),
        new VStack(HorizontalAlignment.Leading, 0f)
        {
            new HStack(VerticalAlignment.Top, 0f)
            {
                Part(
                    forRecords: new RecordListPanel(Records, _recordNames, _recordClicks, tabs),
                    forFiles: new FolderTreePanel(Files, tabs),
                    otherwise: new EitherPart(() => Live.Showing, new LiveTreePanel(Live, tabs), new HierarchyPanel(_session, _hierarchyEdits, _hierarchyClicks, tabs))),
                new Divider(),
                Part(
                    forRecords: new CatalogPanel(Records, _table, _recordNames, _recordClicks),
                    forFiles: new ContentGridPanel(Files, Thumbnails),
                    otherwise: new SceneViewPane(Viewport, _session, _play, new SceneToolContext(_session, Settings, _hierarchyEdits, Viewport.Drawing, Viewport.Sources))),
                new Divider(),
                Part(
                    forRecords: new RecordPanel(Records, _recordEdits, _recordNames, Check),
                    forFiles: new EitherPart(
                        () => _fileForm.Shows,
                        new RecordPanel(_fileRecords, _fileEdits, _recordNames, Check) { OnOpen = record => Records.RevealFile(record.File) },
                        new FilePanel(Files, Preview)),
                    otherwise: new EitherPart(() => Live.Showing, new LivePropertiesPanel(Live, _liveEdits, _liveComponents) { Moves = Moves }, new PropertiesPanel(_session, _selected, _componentEdits, _hierarchyEdits, Commands))),
            }
            .Stretched(),
            new LogPanel(_play.Log, Panels),
            new ProblemsPanel(Check, _session, tabs, Commands, Panels),
        }
        .Stretched()
        .Overlay(new LargePreview(Preview))
        .Overlay(new SettingsOverlay(Settings, SettingsWindow, SettingsCatalog.Pages))
        .Overlay(new CommandPalette(Palette, Commands), Alignment.Top),
        new Divider(),
        new StatusBar(_session, Records, Files, _window, _play.Log, Panels, Check),
    }
    .Stretched()
    .Theme(Theme.Dark));

    /// <summary>One part of the window, such as its left side: what it has for the records or the files while those show, and what it has otherwise.</summary>
    private EitherPart Part(UiView forRecords, UiView forFiles, UiView otherwise) =>
        new(() => Records.Showing, forRecords, new EitherPart(() => Files.Showing, forFiles, otherwise));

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

    /// <summary>What's folded in the forms of the session's project, kept in the person's own folder.</summary>
    private static FormFolds Folds(EditorMemory memory, SceneSession session) =>
        new(memory.Of<FoldedParts>("What's folded in the forms"), session.Folder is { } scenes ? ProjectFolder.Of(scenes).Root : "");

    /// <summary>Shows the open scene in place of whatever does.</summary>
    private void ShowScene() => new SideTabs(Records, Live, Files).Show();

    /// <summary>Shows the scene view, which is there with the running game too.</summary>
    private void ShowSceneView()
    {
        if (!Live.Showing)
        {
            ShowScene();
        }
    }

    /// <summary>Has the records, the files and the running game keep up with the scene and the commands, whoever ran those.</summary>
    private void FollowWhatShows(GameTime time)
    {
        Records.Follow();
        Live.Follow();
        Moves.Update();
        _hierarchyClicks.Follow(time);
        Files.Follow(time, othersShow: Records.Showing || Live.Showing);
        _fileForm.Follow();
        if (Records.Showing || Files.Showing || Live.Showing)
        {
            _hierarchyEdits.Leave();
        }

        foreach (var edits in new[] { _recordEdits, _fileEdits, _componentEdits, _liveEdits })
        {
            edits.Drag(_input);
            edits.Follow();
        }
    }

    /// <summary>
    /// Shows frames as the settings say: in step with the display, or each one at once and no more of them a second than
    /// <see cref="FramesWithoutVsync"/>. The window draws only when something changed, so the limit only counts while
    /// something moves.
    /// </summary>
    private void FollowPacing()
    {
        bool vsync = Settings.Values.Vsync;
        _graphics.Screen.Vsync = vsync;
        _graphics.Screen.MaxFramesPerSecond = vsync ? 0 : FramesWithoutVsync;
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
    /// a key does nothing an agent can't. While the running game shows, they're only for the last things that were moved there
    /// and are saved, as long as nothing else was changed after that. Anything else they'd take back is in a file that doesn't show.
    /// </summary>
    private void UndoAndRedo()
    {
        if (!_input.Ctrl())
        {
            return;
        }

        if (_input.Pressed(Key.Y) || (_input.Shift() && _input.Pressed(Key.Z)))
        {
            if (Live.Showing)
            {
                Moves.Redo();
            }
            else
            {
                Commands.Run("redo");
            }
        }
        else if (_input.Pressed(Key.Z))
        {
            _recordEdits.Settle();
            _fileEdits.Settle();
            _componentEdits.Settle();
            _liveEdits.Settle();
            if (Live.Showing)
            {
                Moves.Undo();
            }
            else
            {
                Commands.Run("undo");
            }
        }
    }
}
