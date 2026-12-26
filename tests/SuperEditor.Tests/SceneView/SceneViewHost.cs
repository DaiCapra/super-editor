using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Rendition;
using Super;
using Super.Testing;
using SuperEditor.Commands;
using SuperEditor.Play;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor.Tests.SceneView;

/// <summary>
/// Starts a scene view on a yard of a test's own, seen level with the middle of a crate at the origin from ten units in
/// front of it.
/// </summary>
internal static class SceneViewHost
{
    /// <summary>More ticks than the picture takes to settle, with a frame for each, and to notice a file that changed.</summary>
    public const int LongEnough = SceneRedraw.SettleFrames + 32;

    /// <summary>Two crates beside each other in front of the camera, and a place with nothing to show but its axes.</summary>
    public const string Yard = """
        {
          "entities": {
            "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
            "aside": { "transform": { "position": [3, 0, 0] }, "model": "models/crate.glb" },
            "spot": { "transform": { "position": [-3, 0, 0] } },
          },
        }
        """;

    /// <summary>The whole editor, with an entity selected. Without a runner, the commands are the real ones.</summary>
    public static SceneViewHost<EditorGame> StartEditor(
        string? selected = null, ICommandRunner? commands = null, string yard = Yard, UserData? userData = null)
    {
        var project = TempProject.Yard(yard);
        var run = Editor.Start(Open(project, selected), commands: commands, userData: userData);
        return new SceneViewHost<EditorGame>(project, run, run.Game.Viewport);
    }

    /// <summary>Only the scene view, with an entity selected. Without a runner, the commands are only noted.</summary>
    public static SceneViewHost<BareView> StartBare(
        string? selected = null, EditorSettings? settings = null, ICommandRunner? commands = null, string yard = Yard)
    {
        var project = TempProject.Yard(yard);
        var run = HeadlessGame.Create<BareView>(1, services => services
            .AddSingleton<SceneViewport>()
            .AddSingleton(Open(project, selected))
            .AddSingleton(settings ?? new EditorSettings())
            .AddSingleton(commands ?? new NotingRunner())
            .AddSingleton<EditorPanels>());
        run.Ticks(2);
        return new SceneViewHost<BareView>(project, run, run.Game.Viewport);
    }

    /// <summary>Looks at a point from this far in front of it, level with it.</summary>
    public static void LookAt(this SceneCamera camera, Vector3 point, float distance)
    {
        camera.Pivot = point;
        camera.Yaw = 0f;
        camera.Pitch = 0f;
        camera.Distance = distance;
    }

    /// <summary>
    /// The whole editor on a yard whose game was built with these models, seen as it shows a scene that was just opened.
    /// </summary>
    public static SceneViewHost<EditorGame> StartBuilt(string yard, params (string Name, ModelData? Model)[] models)
    {
        var project = TempProject.Yard(yard);
        CookedBuild.AddGame(project);
        CookedBuild.Write(project, models);
        var run = Editor.Start(project.Open(), GamePlay.For(project.Root));
        return new SceneViewHost<EditorGame>(project, run, run.Game.Viewport);
    }

    private static SceneSession Open(TempProject project, string? selected)
    {
        var session = project.Open(selected);
        session.Camera.LookAt(new Vector3(0f, 0.5f, 0f), 10f);
        return session;
    }
}

/// <summary>A run with a scene view in it, and what a person does there with the mouse.</summary>
internal sealed class SceneViewHost<TGame>(TempProject project, HeadlessRun<TGame> run, SceneViewport viewport) : EditorHost<TGame>(project, run)
    where TGame : class, IGame
{
    public SceneCamera Camera => Session.Camera;

    public SceneViewport Viewport => viewport;

    /// <summary>The game inside the scene view, as the engine runs it.</summary>
    public InnerGame Picture => Assert.Single(Run.Service<InnerGames>().Running);

    /// <summary>The middle of the view in the window.</summary>
    public Vector2 Middle => viewport.Pane.Middle;

    /// <summary>Where a point of the world shows in the window.</summary>
    public Vector2 OnScreen(Vector3 point)
    {
        var pane = viewport.Pane;
        return new Vector2(pane.X, pane.Y) + Camera.Current.Pixel(point, new Vector2(pane.Width, pane.Height))!.Value;
    }

    /// <summary>Where what's placed under a key stands in the world.</summary>
    public Vector3 PlaceOf(string key) => Assert.Single(Session.Placed, placed => placed.Key == key).World.Translation;

    public void MoveTo(Vector2 place, int ticks = 1) => Run.MoveTo(place, ticks);

    /// <summary>Moves the mouse to where a point of the world shows.</summary>
    public void MoveTo(Vector3 point, int ticks = 1) => MoveTo(OnScreen(point), ticks);

    /// <summary>Presses the left button where a point of the world shows and holds it.</summary>
    public void HoldAt(Vector3 point) => Run.HoldAt(OnScreen(point));

    public void LetGo(MouseButton button = MouseButton.Left, int ticks = 1) => Run.LetGo(button, ticks);

    /// <summary>Clicks where a point of the world shows.</summary>
    public void ClickAt(Vector3 point) => ClickAt(OnScreen(point));

    /// <summary>Drags with the left button from where one point of the world shows to where another does.</summary>
    public void Drag(Vector3 from, Vector3 to) => Run.Drag(OnScreen(from), OnScreen(to) - OnScreen(from));

    /// <summary>Drags from the middle of the view with a button.</summary>
    public void Drag(MouseButton button, Vector2 by) => Run.Drag(Middle, by, button);

    /// <summary>
    /// Scales the interface, which gives the view other pixels to fill, and waits for the new picture that takes once the
    /// view has settled.
    /// </summary>
    public void ScaleToNewPicture()
    {
        Run.UiScale = 2f;
        for (int i = 0; i < SceneViewport.SettleTicks * 2 && viewport.Pictures == 1; i++)
        {
            Run.Ticks(1);
        }
    }

    /// <summary>Checks that the scene view isn't drawn however long nothing changes.</summary>
    public void AssertRests()
    {
        int frames = viewport.Game!.Frames;

        Assert.False(viewport.WantsFrame);
        Assert.True(Picture.Hidden);
        Run.Ticks(SceneViewHost.LongEnough);
        Assert.Equal(frames, viewport.Game.Frames);
        Assert.False(viewport.WantsFrame);
    }
}
