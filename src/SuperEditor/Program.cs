using Microsoft.Extensions.DependencyInjection;
using Rendition;
using Super;
using SuperEditor;
using SuperEditor.Browser;
using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Docking;
using SuperEditor.Palette;
using SuperEditor.Play;
using SuperEditor.Projects;
using SuperEditor.Records;
using SuperEditor.SceneView;
using SuperEditor.Settings;

// --do, --commands and --describe answer in text and end without a window. The exit code is set rather than returned, as
// Super sets it the same way for a screenshot and a returned one would hide that.
if (CommandLine.Run(args, Console.Out) is { } exitCode)
{
    Environment.ExitCode = exitCode;
    return;
}

// The scene view is an inner game's picture, which only Vulkan draws, so the editor asks for Vulkan outright. Its own
// world is empty behind the interface, so nothing that costs GPU time is on for it: the scene view has its own settings.
var graphics = Graphics.Fastest();
graphics.Screen.Backend = GpuBackend.Vulkan;

// Frames show at once and don't wait for the display, which would keep one or two in a queue and so show the scene
// view's camera where the hand was a few hundredths of a second ago. EditorGame limits how many come in a second, and
// follows the setting that makes them wait. While someone works in another program a few a second are enough, which
// still follow files changing on disk.
graphics.Screen.Vsync = false;
graphics.Screen.MaxFramesPerSecond = EditorGame.FramesWithoutVsync;
graphics.Screen.UnfocusedMaxFramesPerSecond = 10;

#if SUPER_SOURCE
// The window draws only when something it shows has changed, so the GPU rests while the editor stands still. The released
// Super doesn't have this setting yet, so it's only here when the editor is built with Super's source.
graphics.Screen.DrawOnDemand = true;
#endif

// What to open comes first on the command line: a project's folder, a folder of scenes or one scene file. Super's own
// options all start with dashes, and it leaves the rest for the game to read.
string? open = args.Length > 0 && !args[0].StartsWith('-') ? args[0] : null;
if (open is null)
{
    // With nothing to open, it's the window that lists the projects, which starts an editor on the one that's picked.
    Game.Run<ProjectsGame>(new GameOptions
    {
        Title = "Super Editor",
        Id = "super-editor",
        Width = 900,
        Height = 600,
        Borderless = WindowFrame.IsSupported,
        Graphics = graphics,
    }, HideReloads);
    return;
}

// Super's line about changed source files would cover the title, and its key, F2, is the editor's own for renaming.
static void HideReloads(IServiceCollection services)
{
#if SUPER_SOURCE
    services.AddSingleton(new ReloadStatus { Shown = false, ToggleKey = null });
#endif
}

var session = SceneSession.Start(open);

// What comes after an option on the command line, or null when the option isn't there or is the last thing on it.
string? After(string option) => args.SkipWhile(arg => arg != option).Skip(1).FirstOrDefault();

// --tab props/torch opens that scene in a tab too, and shows it, such as for a screenshot of the tabs.
if (args.Contains("--tab"))
{
    string? tab = After("--tab");
    if (tab is null || !session.Names.Contains(tab))
    {
        Console.Error.WriteLine(tab is null ? "--tab needs the name of a scene after it, such as props/torch." : $"There's no scene {tab}.");
        Environment.ExitCode = 1;
        return;
    }

    session.Open(tab);
}

// --select door/handle starts with that entity selected, such as for a screenshot of it.
session.Select(After("--select"), reveal: true);

// --view top looks at the scene straight from that side, and --camera door-cam through that entity's own camera, such as
// for a screenshot of what the game shows. One that isn't there ends the editor, as a picture of something else would be
// taken for it.
if ((args.Contains("--view") && After("--view") is null ? "--view needs the name of a view after it, such as top."
    : args.Contains("--camera") && After("--camera") is null ? "--camera needs the path of an entity after it."
    : StartView.Apply(session, After("--view"), After("--camera"))) is { } wrong)
{
    Console.Error.WriteLine(wrong);
    Environment.ExitCode = 1;
    return;
}

// The game of the project that was opened, for Play, and for checking its content. Both end with the editor.
using var play = GamePlay.For(open);
using var check = new ContentCheck(play, session);

// --show-record items/axe starts with the records showing and that one selected, such as for a screenshot of its form.
var records = new RecordSession(session, check);
if (After("--show-record") is { } record)
{
    records.Reveal(record);
}

// --show-files starts with the project's files showing, --show-files models with that folder open, and --show-files
// models/axe.glb with that file selected, such as for a screenshot of it.
ContentBrowser? files = null;
bool showsFiles = args.Contains("--show-files");
if (showsFiles)
{
    files = new ContentBrowser(session, records);
    files.Show(true);
    string shown = After("--show-files") is { } path && !path.StartsWith('-') ? path : "";
    files.Enter(shown);
    files.Select(shown);
}

// --settings starts with the settings window open, and --settings camera on that page, such as for a screenshot of it.
var settingsWindow = new SettingsWindowState();
if (args.Contains("--settings"))
{
    settingsWindow.Show(After("--settings") is { } page && !page.StartsWith('-') ? page : null);
}

// --palette starts with the command palette open, and --palette "scene set" with that in its box, such as for a
// screenshot of it.
var palette = new CommandPaletteState();
if (args.Contains("--palette"))
{
    palette.Show(After("--palette") is { } query && !query.StartsWith('-') ? query : null);
}

// --show-game starts with the Game panel showing, such as for a screenshot of it.
var gameView = new GameView(play);
bool showsGame = args.Contains("--show-game");

Game.Run<EditorGame>(
    new GameOptions
    {
        Title = "Super Editor",
        Id = "super-editor",
        Width = 1600,
        Height = 900,
        // Twice as many ticks as a 60 Hz display shows frames, so the scene view's camera follows the hand closely. The
        // mouse is read once a tick, and at the display's own rate a frame now and then comes before its tick and shows
        // the camera where it was, and the next one shows it two steps on, which is felt as a stutter.
        TicksPerSecond = EditorGame.FramesWithoutVsync,
        // The editor draws its own title bar there; see WindowFrame.
        Borderless = WindowFrame.IsSupported,
        Graphics = graphics,
    },
    services =>
    {
        services
            .AddSingleton(session)
            .AddSingleton(play)
            .AddSingleton(check)
            .AddSingleton(settingsWindow)
            .AddSingleton(palette)
            .AddSingleton(gameView)
            .AddSingleton(records);

        HideReloads(services);

        if (files is not null)
        {
            services.AddSingleton(files);
        }

        // Panels or a drawing given here neither start from what the editor remembers nor change it. A screenshot gets
        // both, as it's of the editor as it's asked for, not as the last run happened to leave it.
        bool screenshot = args.Contains("--screenshot");

        // --log starts with the log showing, such as for a screenshot of it, --problems with the problems in its place, and
        // --tasks with the background tasks in the corner. --float files starts with that panel floating over the others.
        if (screenshot || showsFiles || showsGame || After("--show-record") is not null || args.Contains("--log") || args.Contains("--problems") || args.Contains("--tasks") || args.Contains("--float"))
        {
            var panels = new EditorPanels { Room = EditorLayout.Room(1280f, 720f) };
            if (After("--show-record") is not null)
            {
                panels.Show(EditorPanel.Records);
                panels.Select(EditorPanel.Records);
            }

            if (showsFiles)
            {
                panels.Show(EditorPanel.Files);
                panels.Select(EditorPanel.Files);
            }

            if (showsGame)
            {
                panels.Show(EditorPanel.Game);
            }

            if (args.Contains("--log"))
            {
                panels.ShowLog(true);
            }

            if (args.Contains("--problems"))
            {
                panels.ShowProblems(true);
            }

            if (args.Contains("--tasks"))
            {
                panels.ToggleTasks();
            }

            if (Enum.TryParse(After("--float"), ignoreCase: true, out EditorPanel floating))
            {
                panels.Float(floating);
            }

            services.AddSingleton(panels);
        }

        // --draw wireframe starts with the scene view drawing that way, such as for a screenshot of it: shaded, wireframe,
        // shaded-wireframe or unlit.
        if (screenshot || args.Contains("--draw") || args.Contains("--handle"))
        {
            services.AddSingleton(new SceneDrawing
            {
                Mode = SceneDrawing.Named(After("--draw")) ?? DrawMode.Shaded,
                Tool = SceneDrawing.ToolNamed(After("--handle")) ?? HandleTool.Move,
            });
        }
    });
