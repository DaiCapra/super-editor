using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Docking;
using SuperEditor.Fonts;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Keyboard;
using SuperEditor.Live;
using SuperEditor.Logging;
using SuperEditor.Palette;
using SuperEditor.Play;
using SuperEditor.Plugins;
using SuperEditor.Projects;
using SuperEditor.Properties;
using SuperEditor.Records;
using SuperEditor.Remembering;
using SuperEditor.SceneView;
using SuperEditor.Settings;
using SuperEditor.Tasks;

namespace SuperEditor;

/// <summary>
/// The editor's window: the title bar along the top, the status bar along the bottom, and between them the panels, which
/// can be dragged beside, under or on top of each other, or left to float over the others. To start with, the hierarchy of the open
/// scene is on the left, the scene view in the middle with the game, the records and the files behind it, the properties
/// on the right, and the log and the problems along the bottom once they show. The properties are of what was selected last: an
/// entity of the scene or of the running game, a record or a file. The settings window opens over everything between the two bars, and keeps the mouse and keys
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
    private readonly PlacedIn _placedIn;
    private readonly SceneDrop _sceneDrop;
    private readonly HierarchyTree _hierarchyRows;
    private readonly HierarchyKeys _hierarchyKeys;
    private readonly HierarchyClicks _hierarchyClicks;
    private readonly LiveKeep _keeps;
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
    private readonly SceneFileType? _sceneFiles = SceneFileType.OfThisProgram();
    private readonly WindowFrame _window;
    private readonly WindowKeeper _windowKeeper;
    private readonly PopupWatch _popups = new();
    private readonly EditorProgram _program;
    private bool _noted;

    private readonly DockDrag _dock;

    /// <summary>The scene that was open, to notice when someone opens another.</summary>
    private string? _scene;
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
    /// <param name="gameView">The Game tab as it starts. Without one the game plays in the editor's window.</param>
    /// <param name="program">What starts the editor again on the projects window. Without one, it's the program that runs.</param>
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
        ContentBrowser? files = null,
        GameView? gameView = null,
        EditorProgram? program = null)
    {
        _program = program ?? new EditorProgram();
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
        Live = new LiveView(play.Live, session);
        Commands = commands ?? new EditorCommands(session, play.Log, game: Check, records: Records.Folder, running: play.Live,
            view: new EditorView(session, ShowFile, () => Panels.Show(EditorPanel.Scene)));
        Moves = new LiveMoves(Live, session, Commands);
        Settings = new SettingsStore(Memory.Of<EditorSettings>("The settings"));
        SettingsWindow = settingsWindow ?? new SettingsWindowState();
        _settingsRunner = new SettingsWindowRunner(input, SettingsWindow, Settings);
        Palette = palette ?? new CommandPaletteState();
        Palette.Things = new QuickOpen(Files);
        Thumbnails = new Thumbnails(session, Records, play, content);
        Preview = new FilePreview(Files, play, inner, content, audio);
        LogText = new LogSelection(play.Log, CopyText);
        _paletteKeys = new CommandPaletteKeys(input, Palette, Settings.Values);
        _hierarchyEdits = new HierarchyEdits(session, Commands, Settings.Values);
        FileNames = new FileEdits(Files, session, _hierarchyEdits, Commands);
        _placedIn = new PlacedIn(session, Commands);
        _hierarchyRows = new HierarchyTree(session, Live);
        _hierarchyKeys = new HierarchyKeys(input, session, _hierarchyRows, _hierarchyEdits, Settings.Values);
        _hierarchyClicks = new HierarchyClicks(input, session, _hierarchyRows);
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
        var values = new LiveValues(Live, session);
        _keeps = new LiveKeep(Live, values, session, _components, Commands);
        _componentEdits = new FieldEdits(_selected, Commands, folds) { Editors = editors, Preview = models, InGame = values.Now };
        _liveComponents = new LiveEdits(Live, Moves);
        _liveEdits = new FieldEdits(_liveComponents, _liveComponents);
        _table = new CatalogTable(Records, _recordEdits);
        _recordNames = new RecordNames(Records, Commands);
        _recordClicks = new RecordClicks(input, Records, _recordNames, Settings.Values);
        _recordKeys = new RecordKeys(input, Records, _recordNames, _table, Settings.Values);
        _browserKeys = new BrowserKeys(input, Files, Preview, Settings.Values);
        _window = new WindowFrame(() => display.UiScale * display.PixelsPerPoint);
        _windowKeeper = new WindowKeeper(Memory.Of<KeptWindow>("Where the window is"));
        GameView = gameView ?? new GameView(play);
        GameView.Host ??= new GameHost(() => _window.Handle);
        GameView.Panels = Panels;
        _scene = session.Name;
        _dock = new DockDrag(Panels, input, () => display.UiScale * display.PixelsPerPoint);
        FollowPicks();
        drawing ??= new SceneDrawing(Memory.Of<KeptDrawing>("How the scene view draws"));
        Viewport = new SceneViewport(inner, input, display, session, Settings.Values, Commands, Panels, drawing, play, Settings.Change, Records.Folder,
            new SceneSources(session, Commands, Moves));
        _sceneDrop = new SceneDrop(Files, _hierarchyEdits, Viewport);

        // Tab goes from one field of a form to the next, as anyone filling in three numbers expects.
        input.TabMovesFocus = true;

        // Set in here, it's the scale of the very first frame.
        FollowScale();
        FollowPacing();
        FrameScene();
    }

    /// <summary>The scene view, for a test to look at.</summary>
    public SceneViewport Viewport { get; }

    /// <summary>The Game tab, for a test to look at.</summary>
    public GameView GameView { get; }

    /// <summary>
    /// Whether someone is at the editor, or plays the game in it. The window has no focus while they do, as the game's own has.
    /// </summary>
    public bool Attended { get; private set; }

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

    /// <summary>What makes and renames the project's files, for a test to look at.</summary>
    public FileEdits FileNames { get; }

    /// <summary>The small pictures of the project's files, for a test to look at.</summary>
    public Thumbnails Thumbnails { get; }

    /// <summary>What shows of the selected file itself, for a test to look at.</summary>
    public FilePreview Preview { get; }

    /// <summary>What shows of the running game's inside, for a test to look at.</summary>
    public LiveView Live { get; }

    /// <summary>What moves the running game's entities, for a test to look at.</summary>
    public LiveMoves Moves { get; }

    /// <summary>What's selected in the log, for a test to look at.</summary>
    public LogSelection LogText { get; }

    /// <summary>What was last copied from the log, for a test to look at.</summary>
    public string? Copied { get; private set; }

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

    /// <summary>Has the panels follow what's selected in them, and show what asks to be seen.</summary>
    private void FollowPicks()
    {
        _session.Chosen = some => Pick(EditorPanel.Scene, some);
        Live.Chosen = () => Panels.Select(EditorPanel.Scene);
        Records.Asked = () => Panels.Show(EditorPanel.Records);
        Records.Chosen = some => Pick(EditorPanel.Records, some);
        Files.Asked = () => Panels.Show(EditorPanel.Files);
        Files.SceneAsked = ShowScene;
        Files.Chosen = some => Pick(EditorPanel.Files, some);

        void Pick(EditorPanel panel, bool some)
        {
            if (some)
            {
                Panels.Select(panel);
            }
            else
            {
                Panels.Work(panel);
            }
        }
    }

    /// <summary>Has the records, the files and the running game know whether they're in sight, as the panels have it.</summary>
    private void FollowPanels()
    {
        bool records = Panels.IsVisible(EditorPanel.Records) || Panels.Subject == PropertiesOf.Record;
        if (records != Records.Showing)
        {
            Records.Show(records);
        }

        bool files = Panels.IsVisible(EditorPanel.Files) || Panels.Subject == PropertiesOf.File;
        if (files != Files.Showing)
        {
            Files.Show(files);
        }

        Live.List(Panels.IsVisible(EditorPanel.Hierarchy) || Panels.IsVisible(EditorPanel.Properties), Panels.IsVisible(EditorPanel.Scene));
    }

    /// <summary>Takes over the window's frame, puts the window where it was last time and follows where it goes.</summary>
    private void KeepWindow()
    {
        if (_window.Handle == 0)
        {
            _window.Attach();
            if (_window.Handle != 0)
            {
                _window.Place(_windowKeeper.Bounds, _windowKeeper.Maximized);
            }
        }
        else if (_window.Placement is var (bounds, maximized))
        {
            _windowKeeper.Follow(bounds, maximized);
        }
    }

    public void Update(GameTime time)
    {
        FollowPanels();

        // Only a window someone sees has a size. A test or a screenshot has no frame to take over.
        if (_display.Size is not null)
        {
            KeepWindow();
            NoteProject();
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

        _play.Muted = Settings.Values.MuteGame;
        _play.Update();
        BuildFieldEditors();
        bool awake = _display.Size is not null && _input.Window.HasFocus;
        Attended = _input.Window.HasFocus || GameView.Host is { IsSupported: true, HasKeyboard: true };
        bool attended = _display.Size is not null && Attended;
        _play.Ahead.Update(attended && Settings.Values.BuildAhead);
        _play.Standby.Update(Settings.Values is { KeepGameReady: true, BuildAhead: true, PlayInside: true }, attended);
        _sceneFiles?.Update(awake, Settings.Values.OpenSceneFiles);
        _schemas.Update(awake && Settings.Values.RefreshSchemas);
        if (Check.Update() && Check.Problems.Count > 0 && !Check.ByItself)
        {
            Panels.ShowProblems(true);
        }

        FollowScale();
        FollowPacing();

        // The palette opens over the settings window too, so what's left of the keys after it is that window's.
        // A shortcut that waits for new keys has them all first.
        bool taken = (!Palette.Open && _settingsRunner.Listen()) || _paletteKeys.Update(time);
        taken |= _settingsRunner.Update(hasKeys: !taken);
        taken |= _dock.Held is not null;
        _dock.Update();
        bool toScene = !taken && !_hierarchyEdits.TakesKeys(_input) && !_recordNames.TakesKeys(_input) && !FileNames.TakesKeys(_input) && !_recordEdits.TakesKeys(_input) && !_fileEdits.TakesKeys(_input) && !_componentEdits.TakesKeys(_input) && !_liveEdits.TakesKeys(_input);
        // The game has the keyboard while it's played in its tab, and none of its keys come here by themselves.
        if (GameView.Pressed(Keys(Shortcuts.Stop)) && _play.CanStop)
        {
            _play.Stop();
        }

        if (GameView.Pressed(Keys(Shortcuts.Borderless)) && _play.CanStop)
        {
            ToggleBorderless();
        }

        if (!taken)
        {
            // Stop comes before Play, so that with the same keys for both they stop a game that plays and start one that doesn't.
            _input.DoPressed(
                (Keys(Shortcuts.Projects), true, ShowProjects),
                (Keys(Shortcuts.SceneTab), true, () => Panels.Show(EditorPanel.Scene)),
                (Keys(Shortcuts.GameTab), true, () => Panels.Show(EditorPanel.Game)),
                (Keys(Shortcuts.NextScene), true, () => _session.StepTab(1)),
                (Keys(Shortcuts.PreviousScene), true, () => _session.StepTab(-1)),
                (Keys(Shortcuts.CloseScene), _session.Name is not null && Panels.IsVisible(EditorPanel.Scene), () => _session.Close(_session.Name!)),
                (Keys(Shortcuts.Stop), _play.CanStop, _play.Stop),
                (Keys(Shortcuts.Borderless), _play.CanStop && !GameView.HeldFromGame(Keys(Shortcuts.Borderless)), ToggleBorderless),
                (Keys(Shortcuts.Play), _play.CanPlayOrStop && !GameView.HeldFromGame(Keys(Shortcuts.Play)), StartGame));
        }

        bool sceneShows = Panels.IsVisible(EditorPanel.Scene);
        if (sceneShows && PressesScene())
        {
            Panels.Work(EditorPanel.Scene);
        }

        // The scene and the hierarchy share their keys, so the view has them unless other files or records are worked on.
        var worked = Panels.Worked;
        bool elsewhere = worked is EditorPanel.Records or EditorPanel.Files;
        Viewport.Update(time, steer: toScene && sceneShows, shown: sceneShows, keys: !elsewhere);
        Thumbnails.Update();
        Preview.Update(Preview.Large || (Panels.Subject == PropertiesOf.File && Panels.IsVisible(EditorPanel.Properties)));
        Files.Width = ContentGridPanel.RoomIn(PanelPair.ChosenWidth(Panels, EditorPanel.Files));

        LogText.Update(_input, time, _display.UiScale * _display.PixelsPerPoint);
        bool toLog = toScene && !Viewport.Dragging && LogKeys();

        // While something in the scene view is being dragged the keys are the drag's: Escape gives it up and does
        // nothing else.
        if (toScene && !toLog && !Viewport.Dragging)
        {
            UndoAndRedo(ofGame: Live.Showing && !elsewhere);
            if (worked == EditorPanel.Files)
            {
                _browserKeys.Update();
            }
            else if (worked == EditorPanel.Records)
            {
                _recordKeys.Update();
            }
            else if (Viewport.Sources.Live is { } game && _input.Pressed(Keys(Shortcuts.Snap)))
            {
                game.Snap(SnapGrid.StepOf(Settings.Values));
            }
            else
            {
                _hierarchyKeys.Update();
            }
        }

        FollowWhatShows(time);
        PlaceGame(time);
    }

    /// <summary>The keys a shortcut has now.</summary>
    private KeyChord? Keys(Shortcut shortcut) => shortcut.In(Settings.Values);

    private void ToggleBorderless() => Settings.Change(settings => settings.BorderlessGame = !settings.BorderlessGame);

    /// <summary>Does what a click on Play does: plays the game with what's being typed in a form in its files, or stops it.</summary>
    private void StartGame()
    {
        SettleEdits();
        _play.PlayOrStop();
    }

    /// <summary>
    /// Has the projects window list this project as the last one opened, however it was opened. Only a window that someone
    /// sees does, so a screenshot leaves the list alone.
    /// </summary>
    private void NoteProject()
    {
        if (!_noted && _session.Folder?.Project is { } project)
        {
            new ProjectList(Memory.Of<KeptProjects>("The list of projects")).Open(project);
        }

        _noted = true;
    }

    /// <summary>Goes back to the projects window, which is an editor of its own, and closes this one once that has started.</summary>
    private void ShowProjects()
    {
        SettleEdits();
        if (_program.Start() is { } problem)
        {
            _play.Log.Add(LogKind.Editor, problem, problem: true);
        }
        else
        {
            _display.Quit();
        }
    }

    /// <summary>Finishes what's being typed or slid in the forms.</summary>
    private void SettleEdits()
    {
        foreach (var edits in new[] { _recordEdits, _fileEdits, _componentEdits, _liveEdits })
        {
            edits.Settle();
        }
    }

    /// <summary>Copies what's selected in the log, and selects all of it with the mouse over it, for the keys of each. Returns whether either was pressed for it.</summary>
    private bool LogKeys()
    {
        if (!Panels.LogOpen)
        {
            return false;
        }

        if (_input.Pressed(Keys(Shortcuts.Copy)) && LogText.Any)
        {
            LogText.Copy();
            return true;
        }

        if (_input.Pressed(Keys(Shortcuts.SelectAll)) && LogText.Hovered)
        {
            LogText.SelectAll();
            return true;
        }

        return false;
    }

    /// <summary>Copies a text. Only a window that someone sees uses their clipboard, and a test leaves it alone.</summary>
    private void CopyText(string text)
    {
        Copied = text;
        if (_display.Size is not null)
        {
            Clipboard.Copy(text);
        }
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
    /// scene view. Nothing in it is animated: popups, switches and buttons show how they end up at once.
    /// </summary>
    public UiView? Ui => _ui ??= Window();

    private WheelSpeed Window() => new(Settings, new VStack(HorizontalAlignment.Leading, 0f)
    {
        _popups.Part("title bar", new TitleBar("Super Editor", _session, _window, _play, Panels, _display.Quit, ShowProjects, SettingsWindow.Toggle, () => Settings.Change(settings => settings.MuteGame = !settings.MuteGame), Settings.Values)).EndsDrags(_dock),
        new Divider(),
        new DockView(Panels, _dock, Content, Actions, _popups, Settings.Values)
            .Stretched()
            .Overlay(_popups.Part("tasks", new TasksWindow(_play.Tasks, Panels)).EndsDrags(_dock), Alignment.BottomTrailing)
            .Overlay(new LargePreview(Preview))
            .Overlay(new SettingsOverlay(Settings, SettingsWindow, SettingsCatalog.Pages))
            .Overlay(new CommandPalette(Palette, Commands), Alignment.Top),
        new Divider(),
        _popups.Part("status bar", new StatusBar(_session, Records, Files, _window, _play.Log, Panels, Check, _play.Tasks)).EndsDrags(_dock),
    }
    .Stretched()
    // Over everything, so the panels under it are as they were when it goes.
    .Overlay(new EitherPart(() => GameView.Borderless, new GameViewPane(GameView) { PaneId = GameViewPane.BorderlessId }, new Spacer().Frame(0f, 0f)))
    .Theme(EditorLook.Theme)
    .Font(EditorFonts.Body)
    .Animations(false));

    /// <summary>What a panel has under its tab.</summary>
    private UiView Content(EditorPanel panel) => panel switch
    {
        EditorPanel.Hierarchy => new HierarchyPanel(_session, _hierarchyRows, _hierarchyEdits, _hierarchyClicks) { Keeps = _keeps },
        EditorPanel.Scene => new SceneViewPane(Viewport, _session, _play, new SceneToolContext(_session, Settings, _hierarchyEdits, Viewport.Drawing, Viewport.Sources), ShowScene, _sceneDrop),
        EditorPanel.Game => new GameViewPane(GameView),
        EditorPanel.Records => new PanelPair(Panels, panel, new RecordListPanel(Records, _recordNames, _recordClicks), new CatalogPanel(Records, _table, _recordNames, _recordClicks)) { KeepsList = true },
        EditorPanel.Files => new PanelPair(Panels, panel, new FolderTreePanel(Files), new ContentGridPanel(Files, FileNames, Thumbnails)),
        EditorPanel.Properties => new EitherPart(() => Panels.Subject == PropertiesOf.Record, new RecordPanel(Records, _recordEdits, _recordNames, Check), new EitherPart(
            () => Panels.Subject == PropertiesOf.File,
            new EitherPart(
                () => _fileForm.Shows,
                new RecordPanel(_fileRecords, _fileEdits, _recordNames, Check) { OnOpen = record => Records.RevealFile(record.File) },
                new FilePanel(Files, Preview, FileNames, _placedIn)),
            new EitherPart(() => Live.OnlyInGame, new LivePropertiesPanel(Live, _liveEdits, _liveComponents) { Moves = Moves }, new PropertiesPanel(_session, _selected, _componentEdits, _hierarchyEdits, Commands)))),
        EditorPanel.Log => new LogPanel(_play.Log, Panels, LogText, Settings.Values),
        _ => new ProblemsPanel(Check, _session, Records, Commands, Panels),
    };

    /// <summary>What a panel has at the end of the line with its tab, or null for nothing.</summary>
    private UiView? Actions(EditorPanel panel) => panel switch
    {
        EditorPanel.Records => new AddRecord(Records, _recordNames),
        EditorPanel.Game => new GameToggles(Settings),
        EditorPanel.Log => new ClearLog(_play.Log),
        EditorPanel.Problems => new CheckButton(Check, Commands),
        _ => null,
    };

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

    /// <summary>Shows the open scene, with its hierarchy.</summary>
    private void ShowScene()
    {
        Panels.Show(EditorPanel.Hierarchy);
        Panels.Show(EditorPanel.Scene);
    }

    /// <summary>The same for a command that names a scene, which means the one in the file and not the running game.</summary>
    private void ShowFile()
    {
        ShowScene();
        Live.Show(false);
    }

    /// <summary>Whether a button of the mouse went down on the scene view itself. The interface keeps every other press from here.</summary>
    private bool PressesScene()
    {
        var at = _input.Mouse.Position / (_display.UiScale * _display.PixelsPerPoint);
        return Viewport.Pane.Contains(at.X, at.Y)
            && (_input.Pressed(MouseButton.Left) || _input.Pressed(MouseButton.Right) || _input.Pressed(MouseButton.Middle));
    }

    /// <summary>Keeps the game in its panel. Opening another scene shows that, when the game is in front of it.</summary>
    private void PlaceGame(GameTime time)
    {
        if (_session.Name != _scene)
        {
            _scene = _session.Name;
            if (GameView.Showing && Panels.PlaceOf(EditorPanel.Game)!.Tabs.Contains(EditorPanel.Scene))
            {
                Panels.Show(EditorPanel.Scene);
            }
        }

        // The game's window is over everything the interface draws, so it makes way for what opens there.
        _popups.Update(_input, time.Scaled(PopupWatch.SureTicks));
        bool opened = Palette.Open || SettingsWindow.Open || Preview.Large;
        float scale = _display.UiScale * _display.PixelsPerPoint;
        var size = _input.ScreenSize / scale;

        // What someone opens over the editor, such as the palette while the game still builds, brings the editor back.
        UiRect? screen = Settings.Values.BorderlessGame && !opened ? new UiRect(0f, 0f, size.X, size.Y) : null;

        // A game that covers the screen covers every tooltip too, such as the one of the Play that was just clicked.
        bool covered = opened || (!GameView.Borderless && _popups.Open);
        GameView.Update(Settings.Values.PlayInside, Panels.InsideOf(EditorPanel.Game), scale, covered, Panels.IsCovered(EditorPanel.Game), Settings.Values.MaximizeGame, screen);
        _window.Cover(GameView.Borderless);
    }

    /// <summary>Has the records, the files and the running game keep up with the scene and the commands, whoever ran those.</summary>
    private void FollowWhatShows(GameTime time)
    {
        Live.Follow();
        FollowPanels();
        Moves.Update();
        _hierarchyClicks.Follow(time);
        Files.Follow(time);
        _fileForm.Follow();
        if (!Panels.IsVisible(EditorPanel.Hierarchy) || Panels.Worked is EditorPanel.Records or EditorPanel.Files)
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
    /// Takes back the last command, or does it again, for the keys of each. Both are commands themselves, so
    /// a key does nothing an agent can't. What was moved in the running game last goes back there too. While one of the game's own
    /// entities is selected they do nothing else, as what's changed on that is in no file.
    /// </summary>
    private void UndoAndRedo(bool ofGame)
    {
        if (_input.Pressed(Keys(Shortcuts.Redo)) || _input.Pressed(Keys(Shortcuts.RedoToo)))
        {
            if (ofGame && Moves.CanRedo)
            {
                Moves.Redo();
            }
            else if (!ofGame || !Live.OnlyInGame)
            {
                Moves.Other("redo");
            }
        }
        else if (_input.Pressed(Keys(Shortcuts.Undo)))
        {
            SettleEdits();
            if (ofGame && Moves.CanUndo)
            {
                Moves.Undo();
            }
            else if (!ofGame || !Live.OnlyInGame)
            {
                Moves.Other("undo");
            }
        }
    }
}
