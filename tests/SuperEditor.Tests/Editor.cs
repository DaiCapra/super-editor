using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using SuperEditor.Commands;
using SuperEditor.Logging;
using SuperEditor.Palette;
using SuperEditor.Play;
using SuperEditor.Projects;
using SuperEditor.Settings;

namespace SuperEditor.Tests;

/// <summary>Starts the editor with no window, as the program starts it with one.</summary>
internal static class Editor
{
    /// <summary>
    /// The editor with this scene open, or with none, after its first frames. Without a game to play it has none,
    /// as when it's started on no project. Without commands it has the real ones of the session's project, and with
    /// some, such as ones that only note what they're asked, those. The log is the game's, so it's only given without one.
    /// </summary>
    public static HeadlessRun<EditorGame> Start(
        SceneSession? session = null,
        GamePlay? play = null,
        ICommandRunner? commands = null,
        EditorLog? log = null,
        EditorPanels? panels = null,
        CommandPaletteState? palette = null,
        SettingsWindowState? settingsWindow = null,
        UserData? userData = null,
        GameView? gameView = null,
        EditorProgram? program = null)
    {
        var open = session ?? SceneSession.Start(null);
        var game = play ?? new GamePlay(null, null, log: log);
        var run = HeadlessGame.Create<EditorGame>(1, services =>
        {
            services.AddSingleton(open).AddSingleton(game);
            Add(commands);
            Add(panels);
            Add(palette);
            Add(settingsWindow);
            Add(userData);
            Add(gameView);
            Add(program);

            void Add<T>(T? given)
                where T : class
            {
                if (given is not null)
                {
                    services.AddSingleton(given);
                }
            }
        });
        run.Ticks(2);
        return run;
    }
}
