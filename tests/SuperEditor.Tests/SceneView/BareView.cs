using Super;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.SceneView;

/// <summary>
/// A game that is only a scene view. It says whether the view steers, as the editor does, and draws what the game
/// inside the view draws, so the run shows the lines that are otherwise only in the inner game's picture.
/// </summary>
internal sealed class BareView(SceneViewport viewport) : IGame
{
    public SceneViewport Viewport => viewport;

    public bool Steers { get; set; } = true;

    public void Update(GameTime time) => viewport.Update(time, Steers);

    public void Draw(View view) => viewport.Game?.Draw(view);
}
