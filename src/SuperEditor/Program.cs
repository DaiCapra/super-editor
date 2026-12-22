using Microsoft.Extensions.DependencyInjection;
using Rendition;
using Super;
using SuperEditor;
using SuperEditor.Play;
using SuperEditor.Settings;

// The scene view is an inner game's picture, which only Vulkan draws, so the editor asks for Vulkan outright. Its own
// world is empty behind the interface, so nothing that costs GPU time is on for it: the scene view has its own settings.
var graphics = Graphics.Fastest();
graphics.Screen.Backend = GpuBackend.Vulkan;

// Frames come no faster than the display shows them, as more would only keep the GPU busy. While someone works in another
// program a few a second are enough, which still follow files changing on disk.
graphics.Screen.Vsync = true;
graphics.Screen.UnfocusedMaxFramesPerSecond = 10;

// What to open comes first on the command line: a project's folder, a folder of scenes or one scene file. Super's own
// options all start with dashes, and it leaves the rest for the game to read.
string? open = args.Length > 0 && !args[0].StartsWith('-') ? args[0] : null;
var session = SceneSession.Start(open);

// --select door/handle starts with that entity selected, such as for a screenshot of it.
int select = Array.IndexOf(args, "--select");
if (select >= 0 && select + 1 < args.Length)
{
    session.Select(args[select + 1], reveal: true);
}

// --settings starts with the settings window open, and --settings camera on that page, such as for a screenshot of it.
var settingsWindow = new SettingsWindowState();
int settings = Array.IndexOf(args, "--settings");
if (settings >= 0)
{
    settingsWindow.Show(settings + 1 < args.Length && !args[settings + 1].StartsWith('-') ? args[settings + 1] : null);
}

// The game of the project that was opened, for Play. It ends with the editor.
using var play = GamePlay.For(open);

Game.Run<EditorGame>(
    new GameOptions
    {
        Title = "Super Editor",
        Id = "super-editor",
        Width = 1600,
        Height = 900,
        // Twice Super's usual rate, so the scene view's camera follows the hand closely.
        TicksPerSecond = 60,
        // The editor draws its own title bar there; see WindowFrame.
        Borderless = WindowFrame.IsSupported,
        Graphics = graphics,
    },
    services => services.AddSingleton(session).AddSingleton(play).AddSingleton(settingsWindow));
