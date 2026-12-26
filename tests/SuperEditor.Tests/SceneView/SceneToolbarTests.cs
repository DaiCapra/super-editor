using System.Numerics;
using Rendition;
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

    private EditorSettings Settings => _host.Game.Settings.Values;

    private UiElement Tool(string id) => _host.Run.Element("scene-tool:" + id);

    /// <summary>Clicks a tool, and gives what follows it this many ticks more.</summary>
    private void Click(string id, int ticks = 0)
    {
        _host.Run.Click("scene-tool:" + id);
        _host.Run.Ticks(ticks);
    }

    /// <summary>Picks a value from a tool that's a menu, which then shows it.</summary>
    private void Pick(string id, string value)
    {
        Click(id);
        _host.Run.PickItem(value);
        Assert.Equal(value, Tool(id).Label);
    }

    /// <summary>Checks that clicks on a tool switch a setting there and back.</summary>
    private void AssertSwitches(string id, bool from, Func<EditorSettings, bool> setting)
    {
        Assert.Equal(from, Tool(id).Checked);
        foreach (bool on in new[] { !from, from })
        {
            Click(id);
            Assert.Equal(on, setting(Settings));
            Assert.Equal(on, Tool(id).Checked);
        }
    }

    /// <summary>Checks all of the settings that a picture profile sets.</summary>
    private void AssertPicture(float scale, bool sun, bool contact, bool occlusion, bool smooth) => Assert.Equal(
        (scale, sun, contact, occlusion, smooth),
        (Settings.RenderScale, Settings.SunShadows, Settings.ContactShadows, Settings.AmbientOcclusion, Settings.AntiAliasing));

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
        SceneTool[] tools = [.. SceneTools.Groups.SelectMany(group => group)];
        Assert.Distinct(tools.Select(tool => tool.Id));
        Assert.All(tools, tool =>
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
    public void Switches_the_grid_off_and_on() =>
        AssertSwitches("grid", from: true, settings => settings.ShowGrid);

    [Fact]
    public void Snaps_the_selected_entity_and_not_one_with_no_place()
    {
        Click("snap");
        Assert.Equal(Yard.Replace("[1.1, 0, 0.4]", "[1, 0, 0.5]"), _host.Project.Read("yard"));

        foreach (string? selected in new[] { "note", null })
        {
            _host.Session.Select(selected);
            _host.Run.Ticks(2);
            Assert.True(Tool("snap").Disabled);
        }
    }

    [Fact]
    public void Switches_snapping_while_moving_on_and_off() =>
        AssertSwitches("snap-moves", from: false, settings => settings.SnapWhileMoving);

    [Fact]
    public void Picks_the_step_that_things_are_snapped_by()
    {
        Assert.Equal("0.25", Tool("snap-step").Label);

        Pick("snap-step", "1");
        Assert.Equal(1f, Settings.SnapStep);

        Click("snap");
        Assert.Equal(Yard.Replace("[1.1, 0, 0.4]", "[1, 0, 0]"), _host.Project.Read("yard"));
    }

    [Fact]
    public void Picks_a_profile_that_sets_what_a_frame_costs_and_says_Custom_when_the_settings_are_none_of_them()
    {
        Assert.Equal("Best", Tool("picture-profile").Label);
        Assert.Same(PictureProfile.All[^1], PictureProfile.Of(new EditorSettings()));

        Pick("picture-profile", "Fast");
        AssertPicture(0.75f, sun: false, contact: false, occlusion: false, smooth: false);
        _host.Run.Ticks(3);
        Assert.Equal(0.75f, _host.Viewport.Game!.Graphics.Screen.RenderScale);
        Assert.False(_host.Viewport.Game.Graphics.Shadowing.SunShadows);

        _host.Game.Settings.Change(settings => settings.SunShadows = true);
        _host.Run.Ticks(2);
        Assert.Equal("Custom", Tool("picture-profile").Label);

        Pick("picture-profile", "Balanced");
        AssertPicture(1f, sun: true, contact: false, occlusion: false, smooth: true);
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
    public void Has_the_engine_draw_the_wireframe_and_the_unlit_colours_of_the_same_world()
    {
        var game = _host.Viewport.Game!;
        int builds = game.Builds;
        Assert.Equal(DebugView.None, game.Graphics.DebugView);

        foreach (var (id, view) in new[]
        {
            ("wireframe", DebugView.Wireframe), ("shaded-wireframe", DebugView.None), ("unlit", DebugView.Unlit), ("shaded", DebugView.None),
        })
        {
            Click(id, ticks: 2);
            Assert.Equal(view, game.Graphics.DebugView);
        }

        Assert.Equal(builds, game.Builds);
    }

    [Fact]
    public void Unlit_has_no_shadows_or_shading_and_the_settings_have_theirs_back_after_it()
    {
        var graphics = _host.Viewport.Game!.Graphics;

        Click("unlit", ticks: 2);
        Assert.False(graphics.Shadowing.SunShadows || graphics.Shadowing.ContactShadows || graphics.Lighting.AmbientOcclusion || graphics.Lighting.Specular);
        Assert.True(Settings.SunShadows);

        Click("shaded", ticks: 2);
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
