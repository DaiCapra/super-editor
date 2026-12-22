using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.Hierarchy;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor.Tests.SceneView;

/// <summary>
/// When the editor draws the scene view's picture and when it leaves it alone. Without a window there's no picture, but
/// a game inside the editor that's hidden isn't drawn there either, so its frames can be counted.
/// </summary>
public class SceneViewRestTests
{
    private const string Yard = """
        {
          "entities": {
            "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
            "aside": { "transform": { "position": [3, 0, 0] }, "model": "models/crate.glb" },
          },
        }
        """;

    /// <summary>More ticks than the picture takes to settle, with a frame for each, and to notice a file that changed.</summary>
    private const int LongEnough = SceneRedraw.SettleFrames + 32;

    /// <summary>The settings page of what the scene view shows. The settings on the others are the camera's and the interface's.</summary>
    private const string ScenePage = "scene-view";

    public static TheoryData<string> SceneSettings =>
        [.. SettingsCatalog.Pages.Single(page => page.Id == ScenePage).Items.Select(setting => setting.Id)];

    private static TempProject Project()
    {
        var project = new TempProject();
        project.Write("yard", Yard);
        return project;
    }

    /// <summary>The editor once its scene view has settled and rests.</summary>
    private static HeadlessRun<EditorGame> StartResting(SceneSession session)
    {
        var run = Editor.Start(session);
        run.Ticks(LongEnough);
        AssertRests(run);
        return run;
    }

    private static InnerGame Picture(HeadlessRun<EditorGame> run) => Assert.Single(run.Service<InnerGames>().Running);

    /// <summary>Checks that the scene view isn't drawn however long nothing changes.</summary>
    private static void AssertRests(HeadlessRun<EditorGame> run)
    {
        var view = run.Game.Viewport;
        int frames = view.Game!.Frames;

        Assert.False(view.WantsFrame);
        Assert.True(Picture(run).Hidden);
        run.Ticks(LongEnough);
        Assert.Equal(frames, view.Game.Frames);
        Assert.False(view.WantsFrame);
    }

    /// <summary>
    /// Checks that a change draws the resting scene view within two ticks, that it's drawn for as long as it takes to
    /// settle, and that it rests again after.
    /// </summary>
    private static void AssertWakes(HeadlessRun<EditorGame> run, Action change)
    {
        var view = run.Game.Viewport;
        int frames = view.Game!.Frames;

        change();
        run.Ticks(2);
        Assert.True(view.Game.Frames > frames, "The change should have drawn the scene view again.");
        Assert.True(view.WantsFrame);
        Assert.False(Picture(run).Hidden);

        run.Ticks(LongEnough);
        Assert.True(view.Game.Frames >= frames + SceneRedraw.SettleFrames, "The scene view should be drawn until the change has settled.");
        AssertRests(run);
    }

    private static Vector2 Middle(SceneViewport viewport) =>
        new(viewport.Pane.X + viewport.Pane.Width / 2f, viewport.Pane.Y + viewport.Pane.Height / 2f);

    [Fact]
    public void Draws_from_the_start_and_rests_once_the_picture_has_settled()
    {
        using var project = Project();
        using var run = Editor.Start(project.Open());
        var view = run.Game.Viewport;

        // Every tick since the first has drawn a frame, as it will until the picture has had enough of them.
        Assert.Equal(2, view.Game!.Frames);
        Assert.True(view.WantsFrame);

        run.Ticks(SceneRedraw.SettleFrames - 3);
        Assert.Equal(SceneRedraw.SettleFrames - 1, view.Game.Frames);
        Assert.False(Picture(run).Hidden);

        run.Ticks(LongEnough);
        Assert.Equal(SceneRedraw.SettleFrames, view.Game.Frames);
        AssertRests(run);
    }

    [Fact]
    public void Draws_when_the_mouse_turns_the_camera_and_the_wheel_zooms_it()
    {
        using var project = Project();
        using var run = StartResting(project.Open());
        var middle = Middle(run.Game.Viewport);

        run.Input.MoveMouse(middle);
        run.Ticks(1);
        run.Input.Hold(MouseButton.Right);
        run.Ticks(1);
        AssertRests(run);

        AssertWakes(run, () => run.Input.MoveMouse(middle + new Vector2(40f, 24f)));
        run.Input.Release(MouseButton.Right);
        run.Ticks(2);
        AssertWakes(run, () => run.Input.Scroll(1f));
    }

    [Fact]
    public void Draws_when_the_camera_is_moved_from_elsewhere_in_any_way()
    {
        using var project = Project();
        var session = project.Open();
        using var run = StartResting(session);
        var camera = session.Camera;

        AssertWakes(run, () => camera.Pivot += new Vector3(1f, 0f, 0f));
        AssertWakes(run, () => camera.Yaw += 0.1f);
        AssertWakes(run, () => camera.Pitch += 0.1f);
        AssertWakes(run, () => camera.Distance *= 2f);
    }

    [Fact]
    public void Draws_in_the_very_tick_that_moves_the_camera()
    {
        using var project = Project();
        using var run = StartResting(project.Open());
        run.Input.MoveMouse(Middle(run.Game.Viewport));
        run.Ticks(1);
        int frames = run.Game.Viewport.Game!.Frames;

        run.Input.Scroll(1f);
        run.Ticks(1);

        Assert.Equal(frames + 1, run.Game.Viewport.Game.Frames);
    }

    [Fact]
    public void Draws_when_something_is_selected_in_the_hierarchy_and_let_go()
    {
        using var project = Project();
        var session = project.Open();
        using var run = StartResting(session);

        AssertWakes(run, () => run.Input.Click(HierarchyPanel.RowId("near")));
        Assert.Equal("near", session.Selected);

        AssertWakes(run, () => run.Input.Press(Key.Up));
        Assert.Equal("aside", session.Selected);

        AssertWakes(run, () => run.Input.Press(Key.Escape));
        Assert.Null(session.Selected);
    }

    [Fact]
    public void Draws_when_the_scenes_file_has_changed()
    {
        using var project = Project();
        using var run = StartResting(project.Open());
        var view = run.Game.Viewport;
        int frames = view.Game!.Frames;
        int builds = view.Game.Builds;

        // The editor looks at the files now and then, so it takes a moment to notice.
        project.Write("yard", Yard.Replace("[3, 0, 0]", "[5, 0, 0]"));
        for (int i = 0; i < LongEnough && view.Game.Builds == builds; i++)
        {
            run.Ticks(1);
        }

        Assert.Equal(builds + 1, view.Game.Builds);
        Assert.True(view.WantsFrame);
        run.Ticks(LongEnough);
        Assert.True(view.Game.Frames >= frames + SceneRedraw.SettleFrames, "The world as it was built again should be drawn until it has settled.");
        AssertRests(run);
    }

    /// <summary>
    /// Every setting on the scene view's page, so one that's added there without the picture following it fails here.
    /// </summary>
    [Theory]
    [MemberData(nameof(SceneSettings))]
    public void Draws_when_a_setting_the_picture_shows_changes(string id)
    {
        using var project = Project();
        using var run = StartResting(project.Open());
        var toggle = Assert.IsType<ToggleSetting>(SettingsCatalog.All.Single(setting => setting.Id == id));
        void Toggle() => run.Game.Settings.Change(values => toggle.Set(values, !toggle.Get(values)));

        AssertWakes(run, Toggle);
        AssertWakes(run, Toggle);
    }

    [Fact]
    public void Draws_when_the_field_of_view_changes()
    {
        using var project = Project();
        using var run = StartResting(project.Open());

        AssertWakes(run, () => run.Game.Settings.Change(values => values.FieldOfView = 80f));
    }

    [Fact]
    public void Rests_through_what_the_picture_does_not_show()
    {
        using var project = Project();
        using var run = StartResting(project.Open());

        run.Game.Settings.Change(values => values.TurnSpeed = 2f);
        run.Input.MoveMouse(Middle(run.Game.Viewport));
        AssertRests(run);
    }

    [Fact]
    public void Draws_a_new_picture_from_its_first_tick_however_long_the_one_before_it_rested()
    {
        using var project = Project();
        using var run = StartResting(project.Open());
        var view = run.Game.Viewport;
        var old = view.Game!;
        int drawn = old.Frames;

        // Another interface scale gives the view other pixels to fill, which takes a new picture once it has settled.
        run.UiScale = 2f;
        for (int i = 0; i < SceneViewport.SettleTicks * 2 && view.Pictures == 1; i++)
        {
            run.Ticks(1);
        }

        Assert.Equal(2, view.Pictures);
        Assert.NotSame(old, view.Game);
        Assert.Equal(drawn, old.Frames);
        Assert.Equal(1, view.Game!.Frames);
        Assert.False(Picture(run).Hidden);

        run.Ticks(LongEnough);
        Assert.Equal(SceneRedraw.SettleFrames, view.Game.Frames);
        AssertRests(run);
    }

    [Fact]
    public void Wants_no_frame_while_there_is_no_picture()
    {
        using var project = Project();
        var session = project.Open();
        var viewport = new SceneViewport(null!, null!, null!, session);

        Assert.False(viewport.WantsFrame);
    }
}
