using Microsoft.Extensions.DependencyInjection;
using Super.Testing;
using SuperEditor.Play;

namespace SuperEditor.Tests;

/// <summary>Starts the editor with no window, as the program starts it with one.</summary>
internal static class Editor
{
    /// <summary>
    /// The editor with this scene open, or with none, after its first frames. Without a game to play it has none,
    /// as when it's started on no project.
    /// </summary>
    public static HeadlessRun<EditorGame> Start(SceneSession? session = null, GamePlay? play = null)
    {
        var open = session ?? SceneSession.Start(null);
        var game = play ?? new GamePlay(null, null);
        var run = HeadlessGame.Create<EditorGame>(1, services => services.AddSingleton(open).AddSingleton(game));
        run.Ticks(2);
        return run;
    }
}
