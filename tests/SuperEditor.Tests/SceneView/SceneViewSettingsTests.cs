using System.Numerics;
using Super;
using SuperEditor.SceneView;
using SuperEditor.Settings;
using static SuperEditor.Tests.SceneView.SceneViewHost;

namespace SuperEditor.Tests.SceneView;

public class SceneViewSettingsTests
{
    /// <summary>How many lines the grid is made of: one each way for every step from one end to the other.</summary>
    private const int GridLines = 2 * (2 * SceneGrid.Reach + 1);

    private static readonly Vector2 Across = new(40f, 0f);
    private static readonly Vector2 Down = new(0f, 40f);

    /// <summary>What the camera looks at as the tests start.</summary>
    private static readonly Vector3 Pivot = new(0f, 0.5f, 0f);

    /// <summary>The middle of the crate that isn't at the origin.</summary>
    private static readonly Vector3 Aside = new(3f, 0.5f, 0f);

    /// <summary>
    /// The editor with what the mouse and keys do set on the settings it already runs with, as the settings window does.
    /// </summary>
    private static SceneViewHost<EditorGame> StartWith(EditorSettings wanted)
    {
        var host = StartEditor();
        var running = host.Viewport.Settings;
        running.TurnSpeed = wanted.TurnSpeed;
        running.InvertLook = wanted.InvertLook;
        running.ZoomSpeed = wanted.ZoomSpeed;
        running.FlySpeed = wanted.FlySpeed;
        running.FastFlight = wanted.FastFlight;
        return host;
    }

    /// <summary>How far a drag turns the camera round its pivot, as its yaw and pitch.</summary>
    private static Vector2 Orbit(EditorSettings settings, Vector2 by)
    {
        using var host = StartWith(settings);

        host.Drag(MouseButton.Right, by);

        Assert.Equal(Pivot, host.Camera.Pivot);
        return new Vector2(host.Camera.Yaw, host.Camera.Pitch);
    }

    /// <summary>How far a move of the mouse turns the camera on the spot, as its yaw and pitch.</summary>
    private static Vector2 Look(EditorSettings settings, Vector2 by)
    {
        using var host = StartWith(settings);
        var eye = host.Camera.Position;

        // Alt makes the right button turn the camera on the spot, as a person's head turns.
        host.Run.Input.Hold(Key.LeftAlt);
        host.Drag(MouseButton.Right, by);

        Assert.True(Vector3.Distance(eye, host.Camera.Position) < 1e-3f, "Looking round shouldn't move the camera.");
        return new Vector2(host.Camera.Yaw, host.Camera.Pitch);
    }

    /// <summary>How far away the pivot is after one notch of the wheel, from ten units.</summary>
    private static float Zoom(EditorSettings settings)
    {
        using var host = StartWith(settings);

        host.Run.Wheel(host.Middle, 1f);

        return host.Camera.Distance;
    }

    /// <summary>How far the camera flies forwards in ten ticks.</summary>
    private static float Fly(EditorSettings settings, bool fast = false)
    {
        using var host = StartWith(settings);
        host.Run.HoldAt(host.Middle, MouseButton.Right);
        var from = host.Camera.Position;

        if (fast)
        {
            host.Run.Input.Hold(Key.LeftShift);
        }

        host.Run.Input.Hold(Key.W);
        host.Run.Ticks(10);

        Assert.True(host.Camera.Position.Z < from.Z, "W should have flown the camera forwards.");
        return Vector3.Distance(from, host.Camera.Position);
    }

    /// <summary>Whether a picture is drawn with each of the four effects that can be turned off, in the order the tests name them.</summary>
    private static bool[] EffectsOf(SceneViewport viewport)
    {
        var graphics = viewport.Game!.Graphics;
        return [graphics.Shadowing.SunShadows, graphics.Shadowing.ContactShadows, graphics.Lighting.AmbientOcclusion, graphics.Screen.AntiAliasing];
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Turns_twice_as_far_at_twice_the_turn_speed(bool onTheSpot)
    {
        var drag = new Vector2(40f, 24f);
        Func<EditorSettings, Vector2, Vector2> turn = onTheSpot ? Look : Orbit;

        var usual = turn(new EditorSettings(), drag);
        Assert.Equal(-0.2f, usual.X, 4);
        Assert.Equal(0.12f, usual.Y, 4);
        var fast = turn(new EditorSettings { TurnSpeed = 2f }, drag);
        Assert.Equal(usual.X * 2f, fast.X, 4);
        Assert.Equal(usual.Y * 2f, fast.Y, 4);
    }

    [Fact]
    public void Slides_sideways_as_far_as_the_mouse_whatever_the_turn_speed()
    {
        using var host = StartWith(new EditorSettings { TurnSpeed = 3f });
        var before = host.OnScreen(Pivot);

        host.Drag(MouseButton.Middle, Across);

        var now = host.OnScreen(Pivot);
        Assert.Equal(before.X + Across.X, now.X, 1);
        Assert.Equal(before.Y, now.Y, 1);
    }

    [Fact]
    public void Looks_up_when_the_mouse_goes_down_with_invert_look_and_turns_round_the_pivot_as_before()
    {
        var usual = new EditorSettings();
        var inverted = new EditorSettings { InvertLook = true };

        Assert.Equal(0.2f, Look(usual, Down).Y, 4);
        Assert.Equal(-0.2f, Look(inverted, Down).Y, 4);
        Assert.Equal(Look(usual, Across), Look(inverted, Across));
        Assert.Equal(Orbit(usual, Down + Across), Orbit(inverted, Down + Across));
    }

    [Fact]
    public void Zooms_further_for_a_notch_of_the_wheel_at_a_higher_zoom_speed()
    {
        Assert.Equal(10f * 0.85f, Zoom(new EditorSettings()), 4);
        Assert.Equal(10f * 0.85f * 0.85f, Zoom(new EditorSettings { ZoomSpeed = 2f }), 4);
        Assert.InRange(Zoom(new EditorSettings { ZoomSpeed = 0.5f }), 9f, 9.5f);
    }

    [Fact]
    public void Flies_twice_as_far_at_twice_the_fly_speed_and_multiplies_it_by_fast_flight_with_shift()
    {
        float usual = Fly(new EditorSettings());

        Assert.Equal(usual * 2f, Fly(new EditorSettings { FlySpeed = 2f }), 3);
        Assert.Equal(usual * 3f, Fly(new EditorSettings(), fast: true), 3);
        Assert.Equal(usual * 5f, Fly(new EditorSettings { FastFlight = 5f }, fast: true), 3);
        Assert.Equal(usual, Fly(new EditorSettings { FastFlight = 5f }), 3);
        Assert.Equal(usual * 3f, Fly(new EditorSettings { FlySpeed = 0.5f, FastFlight = 6f }, fast: true), 3);
    }

    [Fact]
    public void Sees_the_angle_that_is_set_from_the_next_tick_on_and_frames_the_selection_for_it()
    {
        using var host = StartBare();
        var settings = host.Viewport.Settings;
        Assert.Equal(Radians(50f), host.Camera.FieldOfView);

        settings.FieldOfView = 90f;
        host.Run.Ticks(1);
        Assert.Equal(Radians(90f), host.Camera.FieldOfView, 5);
        Assert.Equal(Radians(90f), host.Run.Camera.FieldOfView, 5);
        Assert.Equal(10f, host.Camera.Distance);

        host.Session.Select("near");
        host.Press(Key.F);
        float wide = host.Camera.Distance;

        settings.FieldOfView = 30f;
        host.Press(Key.F);
        Assert.True(host.Camera.Distance > wide * 2f, "A narrower view has to stand further back to see the same thing.");
    }

    [Theory]
    [InlineData(0f, 10f)]
    [InlineData(-45f, 10f)]
    [InlineData(500f, 120f)]
    [InlineData(float.PositiveInfinity, 120f)]
    [InlineData(float.NaN, 50f)]
    public void Keeps_to_an_angle_a_camera_can_show_whatever_is_set(float set, float shown)
    {
        using var host = StartEditor();

        host.Viewport.Settings.FieldOfView = set;
        host.Run.Ticks(1);

        Assert.Equal(Radians(shown), host.Camera.FieldOfView, 5);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-2f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Goes_at_the_usual_speed_when_a_speed_that_is_set_is_not_a_positive_number(float speed)
    {
        var usual = new EditorSettings { FastFlight = 1f };
        var broken = new EditorSettings { TurnSpeed = speed, ZoomSpeed = speed, FlySpeed = speed, FastFlight = speed };

        Assert.Equal(Orbit(usual, Across), Orbit(broken, Across));
        Assert.Equal(Look(usual, Down), Look(broken, Down));
        Assert.Equal(Zoom(usual), Zoom(broken));
        Assert.Equal(Fly(usual, fast: true), Fly(broken, fast: true));
    }

    [Fact]
    public void Draws_the_grid_only_while_it_is_on()
    {
        using var host = StartBare();
        var debug = host.Run.Debug;

        // From ten units away the grid's lines are a unit apart, so each is as long as its reach both ways.
        int Drawn() => debug.Lines.ToArray().Count(line => Vector3.Distance(line.From, line.To) == 2f * SceneGrid.Reach);
        Assert.Equal(GridLines, Drawn());
        int all = debug.Lines.Length;

        host.Viewport.Settings.ShowGrid = false;
        host.Run.Ticks(1);
        Assert.Equal(0, Drawn());
        Assert.Equal(all - GridLines, debug.Lines.Length);
        Assert.True(debug.Lines.Length > 0, "The spot's axes should still show.");

        host.Viewport.Settings.ShowGrid = true;
        host.Run.Ticks(1);
        Assert.Equal(GridLines, Drawn());
        Assert.Equal(1, host.Viewport.Pictures);
    }

    [Theory]
    [InlineData(nameof(EditorSettings.SunShadows), 0)]
    [InlineData(nameof(EditorSettings.ContactShadows), 1)]
    [InlineData(nameof(EditorSettings.AmbientOcclusion), 2)]
    [InlineData(nameof(EditorSettings.AntiAliasing), 3)]
    public void Turns_an_effect_off_and_on_again_in_the_picture_that_is_running(string setting, int effect)
    {
        using var host = StartEditor();
        var viewport = host.Viewport;
        var property = typeof(EditorSettings).GetProperty(setting)!;
        var image = viewport.Image;
        var game = viewport.Game!;
        Assert.Equal([true, true, true, true], EffectsOf(viewport));

        property.SetValue(viewport.Settings, false);
        host.Run.Ticks(1);
        Assert.Equal(Enumerable.Range(0, 4).Select(i => i != effect), EffectsOf(viewport));
        Assert.Equal(viewport.Settings.AmbientOcclusion, game.Graphics.Lighting.OcclusionHistory);

        property.SetValue(viewport.Settings, true);
        host.Run.Ticks(1);
        Assert.Equal([true, true, true, true], EffectsOf(viewport));
        Assert.True(game.Graphics.Lighting.OcclusionHistory);

        // A new picture waits for the GPU, which would hold the whole window up at each change.
        host.Run.Ticks(SceneViewport.SettleTicks * 2);
        Assert.Equal(1, viewport.Pictures);
        Assert.Same(image, viewport.Image);
        Assert.Same(game, viewport.Game);
    }

    [Fact]
    public void Has_the_effects_right_from_the_first_frame_of_a_picture()
    {
        using var host = StartBare(settings: new EditorSettings { ContactShadows = false, AmbientOcclusion = false });

        host.ScaleToNewPicture();

        // The new picture was drawn on the tick it was started, before it had played one of its own.
        Assert.Equal(2, host.Viewport.Pictures);
        Assert.Equal(0, host.Picture.Time.Tick);
        Assert.Equal([true, false, false, true], EffectsOf(host.Viewport));
    }

    [Fact]
    public void Starts_with_the_settings_it_is_given()
    {
        var settings = new EditorSettings { FieldOfView = 70f, SunShadows = false, ShowGrid = false };
        using var host = StartBare(settings: settings);

        Assert.Same(settings, host.Viewport.Settings);
        Assert.Equal(1, host.Viewport.Pictures);
        Assert.Equal([false, true, true, true], EffectsOf(host.Viewport));
        Assert.Equal(Radians(70f), host.Camera.FieldOfView, 5);
        Assert.True(host.Run.Debug.Lines.Length < GridLines);
    }

    [Fact]
    public void Leaves_the_mouse_and_keys_alone_while_it_is_told_not_to_steer()
    {
        using var host = StartBare();
        var run = host.Run;

        run.Game.Steers = false;
        host.ClickAt(Aside);
        Assert.Null(host.Session.Selected);

        host.Drag(MouseButton.Right, Across);
        host.Drag(MouseButton.Middle, Across);
        run.Input.Hold(Key.LeftAlt);
        host.Drag(MouseButton.Right, Across);
        run.Input.Release(Key.LeftAlt);
        run.Input.Scroll(2f);
        run.Ticks(2);
        host.Session.Select("aside");
        run.Press(Key.F);
        Assert.Equal(Pivot, host.Camera.Pivot);
        Assert.Equal(0f, host.Camera.Yaw);
        Assert.Equal(10f, host.Camera.Distance);
        host.Session.Select(null);

        // The same again once it steers, to know that it was the view that left them alone.
        run.Game.Steers = true;
        host.ClickAt(Aside);
        Assert.Equal("aside", host.Session.Selected);

        host.Drag(MouseButton.Right, Across);
        Assert.NotEqual(0f, host.Camera.Yaw);

        run.Input.Scroll(2f);
        run.Ticks(2);
        Assert.True(host.Camera.Distance < 10f);

        run.Press(Key.F);
        Assert.Equal(3f, host.Camera.Pivot.X, 3);
    }

    [Fact]
    public void Lets_go_of_a_look_that_is_going_when_it_stops_steering()
    {
        using var host = StartBare();
        var mouse = host.Run.Service<Input>().Mouse;

        host.Run.HoldAt(host.Middle, MouseButton.Right);
        Assert.True(mouse.Locked);

        host.Run.Game.Steers = false;
        host.MoveTo(host.Middle + Across);
        Assert.False(mouse.Locked);

        // The button is still down when it steers again, but nobody pressed it over the view since.
        host.Run.Game.Steers = true;
        host.Run.Input.Hold(Key.W);
        host.MoveTo(host.Middle + Across * 2f, ticks: 3);
        Assert.False(mouse.Locked);
        Assert.Equal(0f, host.Camera.Yaw);
        Assert.Equal(Pivot, host.Camera.Pivot);
    }

    [Fact]
    public void Does_not_pick_with_a_click_that_was_going_when_it_stopped_steering()
    {
        using var host = StartBare();

        host.HoldAt(Aside);
        host.Run.Game.Steers = false;
        host.Run.Ticks(1);
        host.Run.Game.Steers = true;
        host.LetGo(ticks: 2);

        Assert.Null(host.Session.Selected);
    }

    [Fact]
    public void Follows_the_window_and_the_settings_while_it_does_not_steer()
    {
        using var host = StartBare();
        var (run, viewport) = (host.Run, host.Viewport);

        run.Game.Steers = false;
        run.UiScale = 2f;
        run.Ticks(SceneViewport.SettleTicks * 2);
        Assert.Equal(EditorLayout.SceneView(run.ScreenSize.X / 2f, run.ScreenSize.Y / 2f), viewport.Pane);
        Assert.Equal(2, viewport.Pictures);
        Assert.Equal((int)MathF.Round(viewport.Pane.Width * 2f), viewport.Image!.Width);

        viewport.Settings.FieldOfView = 80f;
        viewport.Settings.AntiAliasing = false;
        run.Ticks(1);
        Assert.Equal(Radians(80f), host.Camera.FieldOfView, 5);
        Assert.Equal([true, true, true, false], EffectsOf(viewport));
    }
}
