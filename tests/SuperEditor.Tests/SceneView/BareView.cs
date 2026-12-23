using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using SuperEditor.Commands;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor.Tests.SceneView;

/// <summary>
/// A game that is only a scene view. It says whether the view steers, as the editor does, and draws what the game
/// inside the view draws, so the run shows the lines that are otherwise only in the inner game's picture.
/// </summary>
internal sealed class BareView(
    InnerGames inner,
    Input input,
    GameDisplay display,
    SceneSession session,
    EditorSettings settings,
    ICommandRunner? commands = null) : IGame
{
    public SceneViewport Viewport { get; } = new(inner, input, display, session, settings, commands);

    public bool Steers { get; set; } = true;

    /// <summary>The view after its first frames. Without commands nothing in it can be moved.</summary>
    public static HeadlessRun<BareView> Start(SceneSession session, EditorSettings? settings = null, ICommandRunner? commands = null)
    {
        var run = HeadlessGame.Create<BareView>(1, services =>
        {
            services.AddSingleton(session).AddSingleton(settings ?? new EditorSettings());
            if (commands is not null)
            {
                services.AddSingleton(commands);
            }
        });
        run.Ticks(2);
        return run;
    }

    public void Update(GameTime time) => Viewport.Update(time, Steers);

    public void Draw(View view) => Viewport.Game?.Draw(view);
}
