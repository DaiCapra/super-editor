using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor.Tests.SceneView;

public class SceneViewSettingsTests
{
    /// <summary>Two crates beside each other in front of the camera the tests set, and a place with nothing to show but its axes.</summary>
    private const string Yard = """
        {
          "entities": {
            "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
            "aside": { "transform": { "position": [3, 0, 0] }, "model": "models/crate.glb" },
            "spot": { "transform": { "position": [-3, 0, 0] } },
          },
        }
        """;

    /// <summary>How many lines the grid is made of: one each way for every step from one end to the other.</summary>
    private const int GridLines = 2 * (2 * SceneGrid.Reach + 1);

    private static readonly Vector2 Across = new(40f, 0f);
    private static readonly Vector2 Down = new(0f, 40f);

    private static TempProject Project()
    {
        var project = new TempProject();
        project.Write("yard", Yard);
        return project;
    }

    /// <summary>The project's scene, seen level with the crates' middles from ten units in front of the near one.</summary>
    private static SceneSession Open(TempProject project)
    {
        var session = project.Open();
        LookAtTheCrates(session);
        return session;
    }

    private static void LookAtTheCrates(SceneSession session)
    {
        session.Camera.Pivot = new Vector3(0f, 0.5f, 0f);
        session.Camera.Yaw = 0f;
        session.Camera.Pitch = 0f;
        session.Camera.Distance = 10f;
    }

    /// <summary>A scene view with nothing round it, which a test can keep from the mouse and look into.</summary>
    private static HeadlessRun<BareView> StartBare(SceneSession session, EditorSettings? settings = null)
    {
        var run = HeadlessGame.Create<BareView>(1, services => services.AddSingleton(session).AddSingleton(settings ?? new EditorSettings()));
        run.Ticks(2);
        return run;
    }

    private static Vector2 Middle(SceneViewport viewport) =>
        new(viewport.Pane.X + viewport.Pane.Width / 2f, viewport.Pane.Y + viewport.Pane.Height / 2f);

    /// <summary>Where a point of the world shows in the window.</summary>
    private static Vector2 OnScreen(SceneViewport viewport, SceneSession session, Vector3 point)
    {
        var pane = viewport.Pane;
        return new Vector2(pane.X, pane.Y) + session.Camera.Current.Pixel(point, new Vector2(pane.Width, pane.Height))!.Value;
    }

    /// <summary>Drags from the middle of the view with a button, and lets go.</summary>
    private static void Drag<TGame>(HeadlessRun<TGame> run, SceneViewport viewport, MouseButton button, Vector2 by)
        where TGame : class, IGame
    {
        run.Input.MoveMouse(Middle(viewport));
        run.Ticks(1);
        run.Input.Hold(button);
        run.Ticks(1);
        run.Input.MoveMouse(Middle(viewport) + by);
        run.Ticks(1);
        run.Input.Release(button);
        run.Ticks(2);
    }

    private static void Click<TGame>(HeadlessRun<TGame> run, Vector2 at)
        where TGame : class, IGame
    {
        run.Input.MoveMouse(at);
        run.Ticks(1);
        run.Input.Press(MouseButton.Left);
        run.Ticks(3);
    }

    /// <summary>How far a drag turns the camera round its pivot, as its yaw and pitch.</summary>
    private static Vector2 Orbit(EditorSettings settings, Vector2 by)
    {
        using var project = Project();
        var session = Open(project);
        using var run = Editor.Start(session);
        Take(run.Game.Viewport.Settings, settings);

        Drag(run, run.Game.Viewport, MouseButton.Right, by);

        Assert.Equal(new Vector3(0f, 0.5f, 0f), session.Camera.Pivot);
        return new Vector2(session.Camera.Yaw, session.Camera.Pitch);
    }

    /// <summary>How far a move of the mouse turns the camera on the spot, as its yaw and pitch.</summary>
    private static Vector2 Look(EditorSettings settings, Vector2 by)
    {
        using var project = Project();
        var session = Open(project);
        using var run = Editor.Start(session);
        Take(run.Game.Viewport.Settings, settings);
        var eye = session.Camera.Position;

        // Alt makes the right button turn the camera on the spot, as a person's head turns.
        run.Input.Hold(Key.LeftAlt);
        Drag(run, run.Game.Viewport, MouseButton.Right, by);
        run.Input.Release(Key.LeftAlt);

        Assert.True(Vector3.Distance(eye, session.Camera.Position) < 1e-3f, "Looking round shouldn't move the camera.");
        return new Vector2(session.Camera.Yaw, session.Camera.Pitch);
    }

    /// <summary>How far away the pivot is after one notch of the wheel, from ten units.</summary>
    private static float Zoom(EditorSettings settings)
    {
        using var project = Project();
        var session = Open(project);
        using var run = Editor.Start(session);
        Take(run.Game.Viewport.Settings, settings);

        run.Input.MoveMouse(Middle(run.Game.Viewport));
        run.Input.Scroll(1f);
        run.Ticks(2);

        return session.Camera.Distance;
    }

    /// <summary>How far the camera flies forwards in ten ticks.</summary>
    private static float Fly(EditorSettings settings, bool fast = false)
    {
        using var project = Project();
        var session = Open(project);
        using var run = Editor.Start(session);
        Take(run.Game.Viewport.Settings, settings);
        run.Input.MoveMouse(Middle(run.Game.Viewport));
        run.Ticks(1);
        run.Input.Hold(MouseButton.Right);
        run.Ticks(1);
        var from = session.Camera.Position;

        if (fast)
        {
            run.Input.Hold(Key.LeftShift);
        }

        run.Input.Hold(Key.W);
        run.Ticks(10);

        Assert.True(session.Camera.Position.Z < from.Z, "W should have flown the camera forwards.");
        return Vector3.Distance(from, session.Camera.Position);
    }

    /// <summary>Sets what the mouse and keys do on the settings the editor already runs with, as the settings window does.</summary>
    private static void Take(EditorSettings running, EditorSettings wanted)
    {
        running.TurnSpeed = wanted.TurnSpeed;
        running.InvertLook = wanted.InvertLook;
        running.ZoomSpeed = wanted.ZoomSpeed;
        running.FlySpeed = wanted.FlySpeed;
        running.FastFlight = wanted.FastFlight;
    }

    /// <summary>Whether a picture is drawn with each of the four effects that can be turned off, in the order the tests name them.</summary>
    private static bool[] EffectsOf(SceneViewport viewport)
    {
        var graphics = viewport.Game!.Graphics;
        return [graphics.Shadowing.SunShadows, graphics.Shadowing.ContactShadows, graphics.Lighting.AmbientOcclusion, graphics.Screen.AntiAliasing];
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    [Fact]
    public void Turns_twice_as_far_at_twice_the_turn_speed()
    {
        var drag = new Vector2(40f, 24f);
        var fast = new EditorSettings { TurnSpeed = 2f };

        var orbited = Orbit(new EditorSettings(), drag);
        Assert.Equal(-0.2f, orbited.X, 4);
        Assert.Equal(0.12f, orbited.Y, 4);
        var orbitedFast = Orbit(fast, drag);
        Assert.Equal(orbited.X * 2f, orbitedFast.X, 4);
        Assert.Equal(orbited.Y * 2f, orbitedFast.Y, 4);

        var looked = Look(new EditorSettings(), drag);
        Assert.Equal(-0.2f, looked.X, 4);
        Assert.Equal(0.12f, looked.Y, 4);
        var lookedFast = Look(fast, drag);
        Assert.Equal(looked.X * 2f, lookedFast.X, 4);
        Assert.Equal(looked.Y * 2f, lookedFast.Y, 4);
    }

    [Fact]
    public void Slides_sideways_as_far_as_the_mouse_whatever_the_turn_speed()
    {
        using var project = Project();
        var session = Open(project);
        using var run = Editor.Start(session);
        run.Game.Viewport.Settings.TurnSpeed = 3f;
        var pivot = session.Camera.Pivot;
        var before = OnScreen(run.Game.Viewport, session, pivot);

        Drag(run, run.Game.Viewport, MouseButton.Middle, Across);

        var now = OnScreen(run.Game.Viewport, session, pivot);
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
        using var project = Project();
        var session = Open(project);
        using var run = StartBare(session);
        var settings = run.Game.Viewport.Settings;
        Assert.Equal(Radians(50f), session.Camera.FieldOfView);

        settings.FieldOfView = 90f;
        run.Ticks(1);
        Assert.Equal(Radians(90f), session.Camera.FieldOfView, 5);
        Assert.Equal(Radians(90f), run.Camera.FieldOfView, 5);
        Assert.Equal(10f, session.Camera.Distance);

        session.Select("near");
        run.Input.Press(Key.F);
        run.Ticks(2);
        float wide = session.Camera.Distance;

        settings.FieldOfView = 30f;
        run.Input.Press(Key.F);
        run.Ticks(2);
        Assert.True(session.Camera.Distance > wide * 2f, "A narrower view has to stand further back to see the same thing.");
    }

    [Theory]
    [InlineData(0f, 10f)]
    [InlineData(-45f, 10f)]
    [InlineData(500f, 120f)]
    [InlineData(float.PositiveInfinity, 120f)]
    [InlineData(float.NaN, 50f)]
    public void Keeps_to_an_angle_a_camera_can_show_whatever_is_set(float set, float shown)
    {
        using var project = Project();
        var session = Open(project);
        using var run = Editor.Start(session);

        run.Game.Viewport.Settings.FieldOfView = set;
        run.Ticks(1);

        Assert.Equal(Radians(shown), session.Camera.FieldOfView, 5);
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
        using var project = Project();
        var session = Open(project);
        using var run = StartBare(session);
        var viewport = run.Game.Viewport;

        // From ten units away the grid's lines are a unit apart, so each is as long as its reach both ways.
        int Drawn() => run.Debug.Lines.ToArray().Count(line => Vector3.Distance(line.From, line.To) == 2f * SceneGrid.Reach);
        Assert.Equal(GridLines, Drawn());
        int all = run.Debug.Lines.Length;

        viewport.Settings.ShowGrid = false;
        run.Ticks(1);
        Assert.Equal(0, Drawn());
        Assert.Equal(all - GridLines, run.Debug.Lines.Length);
        Assert.True(run.Debug.Lines.Length > 0, "The spot's axes should still show.");

        viewport.Settings.ShowGrid = true;
        run.Ticks(1);
        Assert.Equal(GridLines, Drawn());
        Assert.Equal(1, viewport.Pictures);
    }

    [Theory]
    [InlineData(nameof(EditorSettings.SunShadows), 0)]
    [InlineData(nameof(EditorSettings.ContactShadows), 1)]
    [InlineData(nameof(EditorSettings.AmbientOcclusion), 2)]
    [InlineData(nameof(EditorSettings.AntiAliasing), 3)]
    public void Turns_an_effect_off_and_on_again_in_the_picture_that_is_running(string setting, int effect)
    {
        using var project = Project();
        using var run = Editor.Start(Open(project));
        var viewport = run.Game.Viewport;
        var property = typeof(EditorSettings).GetProperty(setting)!;
        var image = viewport.Image;
        var game = viewport.Game!;
        Assert.Equal([true, true, true, true], EffectsOf(viewport));

        property.SetValue(viewport.Settings, false);
        run.Ticks(1);
        Assert.Equal(Enumerable.Range(0, 4).Select(i => i != effect), EffectsOf(viewport));
        Assert.Equal(viewport.Settings.AmbientOcclusion, game.Graphics.Lighting.OcclusionHistory);

        property.SetValue(viewport.Settings, true);
        run.Ticks(1);
        Assert.Equal([true, true, true, true], EffectsOf(viewport));
        Assert.True(game.Graphics.Lighting.OcclusionHistory);

        // A new picture waits for the GPU, which would hold the whole window up at each change.
        run.Ticks(SceneViewport.SettleTicks * 2);
        Assert.Equal(1, viewport.Pictures);
        Assert.Same(image, viewport.Image);
        Assert.Same(game, viewport.Game);
    }

    [Fact]
    public void Has_the_effects_right_from_the_first_frame_of_a_picture()
    {
        using var project = Project();
        using var run = StartBare(Open(project), new EditorSettings { ContactShadows = false, AmbientOcclusion = false });
        var viewport = run.Game.Viewport;

        run.UiScale = 2f;
        for (int i = 0; i < SceneViewport.SettleTicks * 2 && viewport.Pictures == 1; i++)
        {
            run.Ticks(1);
        }

        // The new picture was drawn on the tick it was started, before it had played one of its own.
        Assert.Equal(2, viewport.Pictures);
        Assert.Equal(0, Assert.Single(run.Service<InnerGames>().Running).Time.Tick);
        Assert.Equal([true, false, false, true], EffectsOf(viewport));
    }

    [Fact]
    public void Starts_with_the_settings_it_is_given()
    {
        using var project = Project();
        var session = Open(project);
        var settings = new EditorSettings { FieldOfView = 70f, SunShadows = false, ShowGrid = false };
        using var run = StartBare(session, settings);

        Assert.Same(settings, run.Game.Viewport.Settings);
        Assert.Equal(1, run.Game.Viewport.Pictures);
        Assert.Equal([false, true, true, true], EffectsOf(run.Game.Viewport));
        Assert.Equal(Radians(70f), session.Camera.FieldOfView, 5);
        Assert.True(run.Debug.Lines.Length < GridLines);
    }

    [Fact]
    public void Leaves_the_mouse_and_keys_alone_while_it_is_told_not_to_steer()
    {
        using var project = Project();
        var session = Open(project);
        using var run = StartBare(session);
        var viewport = run.Game.Viewport;

        run.Game.Steers = false;
        Click(run, OnScreen(viewport, session, new Vector3(3f, 0.5f, 0f)));
        Assert.Null(session.Selected);

        Drag(run, viewport, MouseButton.Right, Across);
        Drag(run, viewport, MouseButton.Middle, Across);
        run.Input.Hold(Key.LeftAlt);
        Drag(run, viewport, MouseButton.Right, Across);
        run.Input.Release(Key.LeftAlt);
        run.Input.Scroll(2f);
        run.Ticks(2);
        session.Select("aside");
        run.Input.Press(Key.F);
        run.Ticks(2);
        Assert.Equal(new Vector3(0f, 0.5f, 0f), session.Camera.Pivot);
        Assert.Equal(0f, session.Camera.Yaw);
        Assert.Equal(10f, session.Camera.Distance);
        session.Select(null);

        // The same again once it steers, to know that it was the view that left them alone.
        run.Game.Steers = true;
        Click(run, OnScreen(viewport, session, new Vector3(3f, 0.5f, 0f)));
        Assert.Equal("aside", session.Selected);

        Drag(run, viewport, MouseButton.Right, Across);
        Assert.NotEqual(0f, session.Camera.Yaw);

        run.Input.Scroll(2f);
        run.Ticks(2);
        Assert.True(session.Camera.Distance < 10f);

        run.Input.Press(Key.F);
        run.Ticks(2);
        Assert.Equal(3f, session.Camera.Pivot.X, 3);
    }

    [Fact]
    public void Lets_go_of_a_look_that_is_going_when_it_stops_steering()
    {
        using var project = Project();
        var session = Open(project);
        using var run = StartBare(session);
        var middle = Middle(run.Game.Viewport);
        var mouse = run.Service<Input>().Mouse;

        run.Input.MoveMouse(middle);
        run.Ticks(1);
        run.Input.Hold(MouseButton.Right);
        run.Ticks(1);
        Assert.True(mouse.Locked);

        run.Game.Steers = false;
        run.Input.MoveMouse(middle + Across);
        run.Ticks(1);
        Assert.False(mouse.Locked);

        // The button is still down when it steers again, but nobody pressed it over the view since.
        run.Game.Steers = true;
        run.Input.MoveMouse(middle + Across * 2f);
        run.Input.Hold(Key.W);
        run.Ticks(3);
        Assert.False(mouse.Locked);
        Assert.Equal(0f, session.Camera.Yaw);
        Assert.Equal(new Vector3(0f, 0.5f, 0f), session.Camera.Pivot);
    }

    [Fact]
    public void Does_not_pick_with_a_click_that_was_going_when_it_stopped_steering()
    {
        using var project = Project();
        var session = Open(project);
        using var run = StartBare(session);

        run.Input.MoveMouse(OnScreen(run.Game.Viewport, session, new Vector3(3f, 0.5f, 0f)));
        run.Ticks(1);
        run.Input.Hold(MouseButton.Left);
        run.Ticks(1);
        run.Game.Steers = false;
        run.Ticks(1);
        run.Game.Steers = true;
        run.Input.Release(MouseButton.Left);
        run.Ticks(2);

        Assert.Null(session.Selected);
    }

    [Fact]
    public void Follows_the_window_and_the_settings_while_it_does_not_steer()
    {
        using var project = Project();
        var session = Open(project);
        using var run = StartBare(session);
        var viewport = run.Game.Viewport;

        run.Game.Steers = false;
        run.UiScale = 2f;
        run.Ticks(SceneViewport.SettleTicks * 2);
        Assert.Equal(EditorLayout.SceneView(run.ScreenSize.X / 2f, run.ScreenSize.Y / 2f), viewport.Pane);
        Assert.Equal(2, viewport.Pictures);
        Assert.Equal((int)MathF.Round(viewport.Pane.Width * 2f), viewport.Image!.Width);

        viewport.Settings.FieldOfView = 80f;
        viewport.Settings.AntiAliasing = false;
        run.Ticks(1);
        Assert.Equal(Radians(80f), session.Camera.FieldOfView, 5);
        Assert.Equal([true, true, true, false], EffectsOf(viewport));
    }

    /// <summary>
    /// A game that is only a scene view. It says whether the view steers, as the editor does, and draws what the game
    /// inside the view draws, so the run shows the lines that are otherwise only in the inner game's picture.
    /// </summary>
    private sealed class BareView(InnerGames inner, Input input, GameDisplay display, SceneSession session, EditorSettings settings) : IGame
    {
        public SceneViewport Viewport { get; } = new(inner, input, display, session, settings);

        public bool Steers { get; set; } = true;

        public void Update(GameTime time) => Viewport.Update(time, Steers);

        public void Draw(View view) => Viewport.Game?.Draw(view);
    }
}
