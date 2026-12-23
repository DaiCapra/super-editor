using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.SceneView;
using static SuperEditor.Tests.RunHelp;

namespace SuperEditor.Tests.SceneView;

/// <summary>What the scene view's tests share: where they look from, and a picture that rests.</summary>
internal static class SceneViewHelp
{
    /// <summary>More ticks than the picture takes to settle, with a frame for each, and to notice a file that changed.</summary>
    public const int LongEnough = SceneRedraw.SettleFrames + 32;

    /// <summary>The project's scene, seen level with the middle of a crate at the origin from ten units in front of it.</summary>
    public static SceneSession Open(TempProject project, string? selected = null)
    {
        var session = project.Open();
        LookAt(session, new Vector3(0f, 0.5f, 0f), 10f);
        session.Select(selected);
        return session;
    }

    /// <summary>The game inside the scene view, as the engine runs it.</summary>
    public static InnerGame Picture<TGame>(HeadlessRun<TGame> run)
        where TGame : class, IGame => Assert.Single(run.Service<InnerGames>().Running);

    /// <summary>
    /// Scales the interface, which gives the view other pixels to fill, and waits for the new picture that takes once the
    /// view has settled.
    /// </summary>
    public static void ScaleToNewPicture<TGame>(HeadlessRun<TGame> run, SceneViewport viewport)
        where TGame : class, IGame
    {
        run.UiScale = 2f;
        for (int i = 0; i < SceneViewport.SettleTicks * 2 && viewport.Pictures == 1; i++)
        {
            run.Ticks(1);
        }
    }

    /// <summary>Checks that the scene view isn't drawn however long nothing changes.</summary>
    public static void AssertRests(HeadlessRun<EditorGame> run)
    {
        var view = run.Game.Viewport;
        int frames = view.Game!.Frames;

        Assert.False(view.WantsFrame);
        Assert.True(Picture(run).Hidden);
        run.Ticks(LongEnough);
        Assert.Equal(frames, view.Game.Frames);
        Assert.False(view.WantsFrame);
    }
}
