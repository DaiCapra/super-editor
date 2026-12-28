using System.Numerics;
using Super;
using SuperEditor.Hierarchy;
using SuperEditor.SceneView;
using SuperEditor.Settings;
using static SuperEditor.Tests.SceneView.SceneViewHost;

namespace SuperEditor.Tests.SceneView;

/// <summary>
/// When the editor draws the scene view's picture and when it leaves it alone. Without a window there's no picture, but
/// a game inside the editor that's hidden isn't drawn there either, so its frames can be counted.
/// </summary>
public sealed class SceneViewRestTests : IDisposable
{
    /// <summary>The settings page of what the scene view shows. The settings on the others are the camera's and the interface's.</summary>
    private const string ScenePage = "scene-view";

    /// <summary>The settings on that page that say where things are put, which the picture shows nothing of.</summary>
    private static readonly string[] Snapping = ["scene-view.snap-step", "scene-view.snap-angle", "scene-view.snap-scale", "scene-view.snap-while-moving"];

    public static TheoryData<string> SceneSettings =>
        [.. SettingsCatalog.Pages.Single(page => page.Id == ScenePage).Items.Select(setting => setting.Id).Where(id => !Snapping.Contains(id))];

    /// <summary>The editor once its scene view has settled and rests.</summary>
    private readonly SceneViewHost<EditorGame> _host = StartEditor();

    public SceneViewRestTests()
    {
        _host.Run.Ticks(LongEnough);
        _host.AssertRests();
    }

    public void Dispose() => _host.Dispose();

    /// <summary>
    /// Checks that a change draws the resting scene view within two ticks, that it's drawn for as long as it takes to
    /// settle, and that it rests again after.
    /// </summary>
    private void AssertWakes(Action change)
    {
        var view = _host.Viewport;
        int frames = view.Game!.Frames;

        change();
        _host.Run.Ticks(2);
        Assert.True(view.Game.Frames > frames, "The change should have drawn the scene view again.");
        Assert.True(view.WantsFrame);
        Assert.False(_host.Picture.Hidden);

        _host.Run.Ticks(LongEnough);
        Assert.True(view.Game.Frames >= frames + SceneRedraw.SettleFrames, "The scene view should be drawn until the change has settled.");
        _host.AssertRests();
    }

    [Fact]
    public void Draws_from_the_start_and_rests_once_the_picture_has_settled()
    {
        using var host = StartEditor();
        var view = host.Viewport;

        // Every tick since the first has drawn a frame, as it will until the picture has had enough of them.
        Assert.Equal(2, view.Game!.Frames);
        Assert.True(view.WantsFrame);

        host.Run.Ticks(SceneRedraw.SettleFrames - 3);
        Assert.Equal(SceneRedraw.SettleFrames - 1, view.Game.Frames);
        Assert.False(host.Picture.Hidden);

        host.Run.Ticks(LongEnough);
        Assert.Equal(SceneRedraw.SettleFrames, view.Game.Frames);
        host.AssertRests();
    }

    [Fact]
    public void Draws_when_the_mouse_turns_the_camera_and_the_wheel_zooms_it()
    {
        _host.Run.HoldAt(_host.Middle, MouseButton.Right);
        _host.AssertRests();

        AssertWakes(() => _host.Run.Input.MoveMouse(_host.Middle + new Vector2(40f, 24f)));
        _host.LetGo(MouseButton.Right, ticks: 2);
        AssertWakes(() => _host.Run.Input.Scroll(1f));
    }

    [Fact]
    public void Draws_when_the_camera_is_moved_or_widened_from_elsewhere_in_any_way()
    {
        var camera = _host.Camera;

        AssertWakes(() => camera.Pivot += new Vector3(1f, 0f, 0f));
        AssertWakes(() => camera.Yaw += 0.1f);
        AssertWakes(() => camera.Pitch += 0.1f);
        AssertWakes(() => camera.Distance *= 2f);
        AssertWakes(() => _host.Run.Game.Settings.Change(values => values.FieldOfView = 80f));
    }

    [Fact]
    public void Draws_in_the_very_tick_that_moves_the_camera()
    {
        _host.MoveTo(_host.Middle);
        int frames = _host.Viewport.Game!.Frames;

        _host.Run.Input.Scroll(1f);
        _host.Run.Ticks(1);

        Assert.Equal(frames + 1, _host.Viewport.Game.Frames);
    }

    [Fact]
    public void Draws_when_something_is_selected_in_the_hierarchy_and_let_go()
    {
        AssertWakes(() => _host.Run.Input.Click(HierarchyPanel.RowId("near")));
        Assert.Equal("near", _host.Session.Selected);

        AssertWakes(() => _host.Run.Input.Press(Key.Up));
        Assert.Equal("aside", _host.Session.Selected);

        AssertWakes(() => _host.Run.Input.Press(Key.Escape));
        Assert.Null(_host.Session.Selected);
    }

    [Fact]
    public void Draws_when_the_scenes_file_has_changed()
    {
        var view = _host.Viewport;
        int frames = view.Game!.Frames;
        int builds = view.Game.Builds;

        // The editor looks at the files now and then, so it takes a moment to notice.
        _host.Project.Write("yard", Yard.Replace("[3, 0, 0]", "[5, 0, 0]"));
        for (int i = 0; i < LongEnough && view.Game.Builds == builds; i++)
        {
            _host.Run.Ticks(1);
        }

        Assert.Equal(builds + 1, view.Game.Builds);
        Assert.True(view.WantsFrame);
        _host.Run.Ticks(LongEnough);
        Assert.True(view.Game.Frames >= frames + SceneRedraw.SettleFrames, "The world as it was built again should be drawn until it has settled.");
        _host.AssertRests();
    }

    /// <summary>
    /// Every setting on the scene view's page that the picture shows, so one that's added there without the picture following it fails here.
    /// </summary>
    [Theory]
    [MemberData(nameof(SceneSettings))]
    public void Draws_when_a_setting_the_picture_shows_changes(string id)
    {
        var setting = SettingsCatalog.All.Single(setting => setting.Id == id);
        void Toggle() => _host.Run.Game.Settings.Change(values =>
        {
            if (setting is ChoiceSetting choice)
            {
                choice.Set(values, choice.Choices.First(option => option != choice.Get(values)));
            }
            else if (setting is ProfileSetting)
            {
                PictureProfile.All.First(profile => !profile.Matches(values)).Apply(values);
            }
            else
            {
                var toggle = Assert.IsType<ToggleSetting>(setting);
                toggle.Set(values, !toggle.Get(values));
            }
        });

        AssertWakes(Toggle);
        AssertWakes(Toggle);
    }

    [Fact]
    public void Draws_with_the_quality_that_is_picked()
    {
        var graphics = _host.Viewport.Game!.Graphics;
        Assert.Equal((1f, true), (graphics.Screen.RenderScale, graphics.Shadowing.SunShadows));

        _host.Run.Game.Settings.Change(PictureProfile.All.Single(profile => profile.Name == "Fast").Apply);
        _host.Run.Ticks(3);

        Assert.Equal((0.75f, false), (graphics.Screen.RenderScale, graphics.Shadowing.SunShadows));
    }

    [Fact]
    public void Rests_through_what_the_picture_does_not_show()
    {
        _host.Run.Game.Settings.Change(values => values.TurnSpeed = 2f);
        _host.Run.Game.Settings.Change(values => values.SnapStep = 1f);
        _host.Run.Game.Settings.Change(values => values.SnapWhileMoving = true);
        _host.Run.Input.MoveMouse(_host.Middle);
        _host.AssertRests();
    }

    [Fact]
    public void Draws_a_picture_of_another_size_at_once_and_until_it_settles_however_long_it_rested()
    {
        var view = _host.Viewport;
        var game = view.Game!;
        int drawn = game.Frames;

        _host.ScaleToNewSize();

        Assert.Equal(2, view.Pictures);
        Assert.Same(game, view.Game);
        Assert.Equal(drawn + 1, game.Frames);
        Assert.False(_host.Picture.Hidden);

        _host.Run.Ticks(LongEnough);
        Assert.InRange(game.Frames - drawn, SceneRedraw.SettleFrames, SceneRedraw.SettleFrames + 1);
        _host.AssertRests();
    }

    [Fact]
    public void Wants_no_frame_while_there_is_no_picture()
    {
        var viewport = new SceneViewport(null!, null!, null!, new SceneSession(), new EditorSettings(), new NotingRunner(), new EditorPanels());

        Assert.False(viewport.WantsFrame);
    }
}
