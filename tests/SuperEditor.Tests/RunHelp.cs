using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;

namespace SuperEditor.Tests;

/// <summary>What tests of several parts of the editor do with a run: look from somewhere, find what shows and where, and click it.</summary>
internal static class RunHelp
{
    /// <summary>Puts the camera level with a point and this far in front of it.</summary>
    public static void LookAt(SceneSession session, Vector3 point, float distance)
    {
        session.Camera.Pivot = point;
        session.Camera.Yaw = 0f;
        session.Camera.Pitch = 0f;
        session.Camera.Distance = distance;
    }

    /// <summary>Where a point of the world shows in the window, in the scene view as the editor has laid it out.</summary>
    public static Vector2 OnScreen(HeadlessRun<EditorGame> run, SceneSession session, Vector3 point) =>
        OnScreen(run.FrameOf("scene-view"), session, point);

    /// <summary>Where a point of the world shows in the window, with the scene view at <paramref name="pane"/> in it.</summary>
    public static Vector2 OnScreen(UiRect pane, SceneSession session, Vector3 point) =>
        new Vector2(pane.X, pane.Y) + session.Camera.Current.Pixel(point, new Vector2(pane.Width, pane.Height))!.Value;

    public static Vector2 Middle(UiRect frame) => new(frame.X + frame.Width / 2f, frame.Y + frame.Height / 2f);

    /// <summary>Whether a view with this id shows.</summary>
    public static bool Has<TGame>(HeadlessRun<TGame> run, string id)
        where TGame : class, IGame
    {
        try
        {
            run.FrameOf(id);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Clicks the view with this id.</summary>
    public static void Click<TGame>(HeadlessRun<TGame> run, string id)
        where TGame : class, IGame
    {
        run.Input.Click(id);
        run.Ticks(3);
    }

    /// <summary>
    /// Clicks a place, with the button down and up again between two ticks. The place is in interface units, as frames
    /// are, and the mouse has to be told it in pixels.
    /// </summary>
    public static void ClickAt<TGame>(HeadlessRun<TGame> run, Vector2 position, MouseButton button = MouseButton.Left)
        where TGame : class, IGame
    {
        run.Input.MoveMouse(position * run.UiScale);
        run.Ticks(1);
        run.Input.Press(button);
        run.Ticks(3);
    }
}
