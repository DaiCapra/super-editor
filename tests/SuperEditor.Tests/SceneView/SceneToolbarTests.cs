using System.Numerics;
using Super.Testing;
using Super.Ui;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor.Tests.SceneView;

/// <summary>The toolbar over the scene view: what it lists, and what a click on each of its tools does.</summary>
public sealed class SceneToolbarTests : IDisposable
{
    /// <summary>A crate that's off the grid, and a note with no place.</summary>
    private const string Yard = """
        {
          "entities": {
            "crate": { "transform": { "position": [1.1, 0, 0.4] }, "model": "models/crate.glb" },
            "note": { "text": "Fragile" },
          },
        }
        """;

    private readonly SceneViewHost<EditorGame> _host = SceneViewHost.StartEditor("crate", yard: Yard);

    public void Dispose() => _host.Dispose();

    private UiElement Tool(string id) => _host.Run.Element("scene-tool:" + id);

    private void Click(string id) => _host.Run.Click("scene-tool:" + id);

    [Fact]
    public void Shows_the_badge_and_every_tool_in_the_corner_of_the_view_and_the_scenes_name_in_the_title_bar()
    {
        var bar = _host.Run.FrameOf("scene-toolbar");
        var view = _host.Run.FrameOf("scene-view");

        Assert.True(_host.Shows("Scene"));
        var name = _host.Run.FrameOf(TitleBar.SceneNameId);
        Assert.Equal("yard", _host.Run.ShownText.Single(shown => shown.Frame == name).Text);
        Assert.True(name.Bottom <= TitleBar.Height && name.Right < bar.Right);
        Assert.InRange(bar.X - view.X, 0f, 20f);
        Assert.InRange(bar.Y - view.Y, 0f, 20f);
        Assert.Equal(SceneTools.All.Select(tool => tool.Id).Distinct(), SceneTools.All.Select(tool => tool.Id));
        Assert.All(SceneTools.All, tool =>
        {
            var frame = _host.Run.FrameOf(tool.ViewId);
            Assert.True(bar.Contains(frame.Middle.X, frame.Middle.Y), $"{tool.Id} should be on the toolbar.");
        });
    }

    [Fact]
    public void Leaves_the_view_as_big_as_it_was_and_the_mouse_beside_it_to_the_scene()
    {
        Assert.Equal(_host.Viewport.Pane, _host.Run.FrameOf("scene-view"));

        // Nothing is behind the middle of the view's lower half, so a click there lets the selection go.
        _host.ClickAt(_host.Middle + new Vector2(0f, _host.Viewport.Pane.Height / 4f));
        Assert.Null(_host.Session.Selected);
    }

    [Fact]
    public void A_click_on_a_tool_is_not_a_click_on_the_scene_behind_it()
    {
        Click("grid");

        Assert.Equal("crate", _host.Session.Selected);
    }

    [Fact]
    public void Switches_the_grid_off_and_on_and_keeps_that_for_the_next_run()
    {
        Assert.True(Tool("grid").Checked);

        Click("grid");
        Assert.False(_host.Game.Settings.Values.ShowGrid);
        Assert.False(Tool("grid").Checked);
        _host.Run.Ticks(40);
        Assert.False(_host.Game.Settings.Unsaved);

        Click("grid");
        Assert.True(_host.Game.Settings.Values.ShowGrid);
        Assert.True(Tool("grid").Checked);
    }

    [Fact]
    public void Snaps_the_selected_entity_and_not_one_with_no_place()
    {
        Click("snap");
        Assert.Equal(Yard.Replace("[1.1, 0, 0.4]", "[1, 0, 0.5]"), _host.Project.Read("yard"));

        _host.Session.Select("note");
        _host.Run.Ticks(2);
        Assert.True(Tool("snap").Disabled);
        _host.Session.Select(null);
        _host.Run.Ticks(2);
        Assert.True(Tool("snap").Disabled);
    }

    [Fact]
    public void Switches_snapping_while_moving_on_and_off_and_keeps_that_for_the_next_run()
    {
        Assert.False(Tool("snap-moves").Checked == true);

        Click("snap-moves");
        Assert.True(_host.Game.Settings.Values.SnapWhileMoving);
        Assert.True(Tool("snap-moves").Checked);
        _host.Run.Ticks(40);
        Assert.False(_host.Game.Settings.Unsaved);

        Click("snap-moves");
        Assert.False(_host.Game.Settings.Values.SnapWhileMoving);
    }

    [Fact]
    public void Picks_the_step_that_things_are_snapped_by()
    {
        Assert.Equal("0.25", Tool("snap-step").Label);

        Click("snap-step");
        _host.Run.PickItem("1");
        Assert.Equal(1f, _host.Game.Settings.Values.SnapStep);
        Assert.Equal("1", Tool("snap-step").Label);

        Click("snap");
        Assert.Equal(Yard.Replace("[1.1, 0, 0.4]", "[1, 0, 0]"), _host.Project.Read("yard"));
    }

    [Fact]
    public void Picks_a_profile_that_sets_what_a_frame_costs_and_says_Custom_when_the_settings_are_none_of_them()
    {
        var settings = _host.Game.Settings;
        Assert.Equal("Best", Tool("picture-profile").Label);
        Assert.Same(PictureProfile.All[^1], PictureProfile.Of(new EditorSettings()));

        Click("picture-profile");
        _host.Run.PickItem("Fast");
        Assert.Equal("Fast", Tool("picture-profile").Label);
        Assert.Equal(0.75f, settings.Values.RenderScale);
        Assert.False(settings.Values.SunShadows || settings.Values.ContactShadows || settings.Values.AmbientOcclusion || settings.Values.AntiAliasing);
        _host.Run.Ticks(3);
        Assert.Equal(0.75f, _host.Viewport.Game!.Graphics.Screen.RenderScale);
        Assert.False(_host.Viewport.Game.Graphics.Shadowing.SunShadows);

        settings.Change(values => values.SunShadows = true);
        _host.Run.Ticks(2);
        Assert.Equal("Custom", Tool("picture-profile").Label);

        Click("picture-profile");
        _host.Run.PickItem("Balanced");
        Assert.Equal((1f, true, false, false, true),
            (settings.Values.RenderScale, settings.Values.SunShadows, settings.Values.ContactShadows, settings.Values.AmbientOcclusion, settings.Values.AntiAliasing));
    }

    [Fact]
    public void Starts_shaded_and_draws_one_way_at_a_time()
    {
        string[] modes = ["wireframe", "shaded-wireframe", "unlit", "shaded"];
        Assert.Equal(["shaded"], modes.Where(mode => Tool(mode).Checked == true));

        foreach (var (id, mode) in modes.Zip([DrawMode.Wireframe, DrawMode.ShadedWireframe, DrawMode.Unlit, DrawMode.Shaded]))
        {
            Click(id);
            Assert.Equal(mode, _host.Viewport.Drawing.Mode);
            Assert.Equal([id], modes.Where(each => Tool(each).Checked == true));
        }
    }

    [Fact]
    public void Draws_the_picture_again_for_another_mode_and_rests_after_it()
    {
        _host.Run.Ticks(SceneViewHost.LongEnough);
        _host.AssertRests();

        Click("shaded-wireframe");
        Assert.True(_host.Viewport.WantsFrame);
        _host.Run.Ticks(SceneViewHost.LongEnough);
        _host.AssertRests();
    }

    [Fact]
    public void Builds_the_world_without_anything_solid_for_the_wireframe_and_with_it_again_after()
    {
        var game = _host.Viewport.Game!;
        int builds = game.Builds;

        Click("shaded-wireframe");
        _host.Run.Ticks(2);
        Assert.Equal(builds, game.Builds);

        Click("wireframe");
        _host.Run.Ticks(2);
        Assert.Equal(builds + 1, game.Builds);

        Click("unlit");
        _host.Run.Ticks(2);
        Assert.Equal(builds + 2, game.Builds);
    }

    [Fact]
    public void Unlit_has_no_shadows_or_shading_and_the_settings_have_theirs_back_after_it()
    {
        var graphics = _host.Viewport.Game!.Graphics;

        Click("unlit");
        _host.Run.Ticks(2);
        Assert.False(graphics.Shadowing.SunShadows || graphics.Shadowing.ContactShadows || graphics.Lighting.AmbientOcclusion || graphics.Lighting.Specular);
        Assert.True(_host.Game.Settings.Values.SunShadows);

        Click("shaded");
        _host.Run.Ticks(2);
        Assert.True(graphics.Shadowing.SunShadows && graphics.Shadowing.ContactShadows && graphics.Lighting.AmbientOcclusion && graphics.Lighting.Specular);
    }

    [Theory]
    [InlineData("wireframe", DrawMode.Wireframe)]
    [InlineData("shaded-wireframe", DrawMode.ShadedWireframe)]
    [InlineData("unlit", DrawMode.Unlit)]
    [InlineData("shaded", DrawMode.Shaded)]
    [InlineData("solid", null)]
    [InlineData(null, null)]
    public void Knows_a_mode_by_its_name_on_the_command_line(string? name, DrawMode? mode) =>
        Assert.Equal(mode, SceneDrawing.Named(name));

    [Fact]
    public void Frames_what_is_selected()
    {
        _host.Camera.LookAt(new Vector3(40f, 0f, 0f), 10f);

        Click("frame");

        Assert.InRange(_host.Camera.Pivot.X, 0.5f, 1.7f);
    }
}
