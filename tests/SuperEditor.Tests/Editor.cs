using Microsoft.Extensions.DependencyInjection;
using Super.Testing;
using SuperEditor.Commands;
using SuperEditor.Logging;
using SuperEditor.Palette;
using SuperEditor.Play;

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
        CommandPaletteState? palette = null)
    {
        var open = session ?? SceneSession.Start(null);
        var game = play ?? new GamePlay(null, null, log: log);
        var run = HeadlessGame.Create<EditorGame>(1, services =>
        {
            services.AddSingleton(open).AddSingleton(game);
            if (commands is not null)
            {
                services.AddSingleton(commands);
            }

            if (panels is not null)
            {
                services.AddSingleton(panels);
            }

            if (palette is not null)
            {
                services.AddSingleton(palette);
            }
        });
        run.Ticks(2);
        return run;
    }
}
