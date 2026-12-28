using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.SceneView;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.SceneView;

/// <summary>The tabs over the scene view, one for each open scene.</summary>
public sealed class SceneTabsTests : IDisposable
{
    private readonly TempProject _project = TempProject.With(
        ("yard", """{ "entities": { "door": { "transform": {}, "children": { "handle": { "transform": {} } } }, "crate": { "transform": { "position": [4, 0, 0] } } } }"""),
        ("props/lamp", TempProject.Lamp),
        ("props/torch", """{ "entities": { "flame": { "transform": {} } } }"""),
        ("rooms/torch", """{ "entities": { "table": { "transform": {} } } }"""));

    private readonly SceneSession _session;

    public SceneTabsTests() => _session = _project.Open();

    public void Dispose() => _project.Dispose();

    [Fact]
    public void Each_scene_that_is_opened_gets_one_tab_in_the_order_they_were_opened()
    {
        Assert.Equal(["yard"], _session.Tabs);

        _session.Open("props/torch");
        _session.Open("props/lamp");
        _session.Open("yard");

        Assert.Equal(["yard", "props/torch", "props/lamp"], _session.Tabs);
        Assert.Equal("yard", _session.Name);
    }

    [Fact]
    public void A_scene_comes_back_as_it_was_left()
    {
        _session.SelectSeveral(["crate", "door/handle"]);
        _session.Toggle("door");
        _session.Camera.Place(new Vector3(1f, 2f, 3f), new Vector3(1f, 0f, 0f));
        _session.Camera.LookFrom(CameraView.Top);
        var before = _session.Camera.Kept;

        _session.Open("props/torch");
        Assert.Empty(_session.Selection);
        _session.Camera.Orbit(new Vector2(50f, 20f));
        _session.Camera.Zoom(3f);
        _session.Select("flame");
        Assert.NotEqual(before, _session.Camera.Kept);
        _session.Open("yard");

        Assert.Equal(["crate", "door/handle"], _session.Selection);
        Assert.Equal("door/handle", _session.Selected);
        Assert.True(_session.IsCollapsed("door"));
        Assert.Equal(before, _session.Camera.Kept);
        Assert.Equal(CameraView.Top, _session.Camera.View);
    }

    [Fact]
    public void A_scene_in_another_tab_follows_what_happens_to_it_meanwhile()
    {
        _session.SelectSeveral(["crate", "door/handle"]);
        _session.Toggle("door");
        _session.Open("props/torch");
        var commands = new EditorCommands(_session, author: "daniel");

        commands.Does("scene rename yard door gate");
        commands.Does("scene remove yard crate");
        commands.Does("rename scenes/yard.scene garden");

        Assert.Equal(["garden", "props/torch"], _session.Tabs);
        Assert.Equal("props/torch", _session.Name);
        _session.Open("garden");
        Assert.Equal(["gate/handle"], _session.Selection);
        Assert.True(_session.IsCollapsed("gate"));
        Assert.Empty(_session.Problems);
    }

    [Fact]
    public void Closing_the_scene_that_shows_goes_to_the_next_one_and_from_the_last_to_the_one_before()
    {
        _session.Open("props/torch");
        _session.Open("props/lamp");
        _session.Open("props/torch");

        Assert.True(_session.Close("props/torch"));
        Assert.Equal(("props/lamp", 2), (_session.Name, _session.Tabs.Count));

        Assert.True(_session.Close("props/lamp"));
        Assert.Equal("yard", _session.Name);

        Assert.False(_session.Close("props/lamp"));
        Assert.Equal(["yard"], _session.Tabs);
    }

    [Fact]
    public void Closing_the_only_scene_leaves_none_open_until_one_is_opened()
    {
        using var run = Editor.Start(_session);
        _session.Select("crate");
        run.Ticks(2);
        Assert.True(run.Shows("crate"));

        run.Click(SceneTabs.CloseId("yard"));
        run.Ticks(2);

        Assert.Null(_session.Name);
        Assert.Empty(_session.Tabs);
        Assert.Empty(_session.Placed);
        Assert.Empty(_session.Selection);
        Assert.False(run.Has(SceneTabs.StripId));
        Assert.False(run.Shows("crate"));
        Assert.Equal(2, run.ShownText.Count(shown => shown.Text == "No scene is open."));

        // One that's added to the folder doesn't open by itself, as it does in a project that had none.
        _project.Write("attic", TempProject.Lamp);
        _session.RefreshNames();
        Assert.Contains("attic", _session.Names);
        Assert.Null(_session.Name);

        _session.Open("yard");
        run.Ticks(2);
        Assert.True(run.Shows("crate"));
        Assert.Equal(["yard"], _session.Tabs);
        Assert.Null(_session.Selected);

        run.PressWith(Key.LeftControl, Key.W);
        Assert.Null(_session.Name);
    }

    [Fact]
    public void A_scene_that_was_closed_opens_afresh()
    {
        _session.Open("props/torch");
        _session.Select("flame");
        _session.Close("props/torch");

        _session.Open("props/torch");

        Assert.Null(_session.Selected);
    }

    [Fact]
    public void A_tab_goes_when_the_file_of_its_scene_does()
    {
        _session.Open("props/torch");
        _session.Open("props/lamp");

        File.Delete(_project.FileOf("props/torch"));
        _session.RefreshNames();
        Assert.Equal(["yard", "props/lamp"], _session.Tabs);

        // The one that shows stays until another does.
        File.Delete(_project.FileOf("props/lamp"));
        _session.RefreshNames();
        Assert.Equal("props/lamp", _session.Name);
        _session.Open("yard");
        Assert.Equal(["yard"], _session.Tabs);
    }

    [Fact]
    public void A_click_on_a_tab_shows_its_scene_and_one_on_its_cross_closes_it()
    {
        using var run = Editor.Start(_session);
        _session.Open("props/torch");
        run.Ticks(1);
        Assert.Equal([("yard", false), ("props/torch", true)], Tabs(run));

        run.Click(SceneTabs.TabId("yard"));
        Assert.Equal("yard", _session.Name);
        Assert.Equal([("yard", true), ("props/torch", false)], Tabs(run));

        run.Click(SceneTabs.CloseId("props/torch"));
        Assert.Equal([("yard", true)], Tabs(run));
    }

    [Fact]
    public void A_tab_closes_the_others_from_its_menu()
    {
        using var run = Editor.Start(_session);
        _session.Open("props/torch");
        _session.Open("props/lamp");
        run.Ticks(1);

        run.Click(SceneTabs.TabId("props/torch"), MouseButton.Right);
        run.PickItem("Close others");

        Assert.Equal(["props/torch"], _session.Tabs);
        Assert.Equal("props/torch", _session.Name);
    }

    [Fact]
    public void The_keys_go_through_the_tabs_round_and_close_the_one_that_shows()
    {
        using var run = Editor.Start(_session);
        _session.Open("props/torch");
        _session.Open("props/lamp");

        run.PressWith(Key.LeftControl, Key.PageDown);
        Assert.Equal("yard", _session.Name);
        run.PressWith(Key.LeftControl, Key.PageUp);
        Assert.Equal("props/lamp", _session.Name);
        run.PressWith(Key.LeftControl, Key.PageUp);
        Assert.Equal("props/torch", _session.Name);

        run.PressWith(Key.LeftControl, Key.W);
        Assert.Equal(["yard", "props/lamp"], _session.Tabs);
        Assert.Equal("props/lamp", _session.Name);
    }

    [Fact]
    public void A_tab_says_the_whole_name_only_when_another_ends_the_same()
    {
        using var run = Editor.Start(_session);
        _session.Open("props/torch");
        run.Ticks(1);
        Assert.Equal(["yard", "torch"], Titles());

        _session.Open("rooms/torch");
        run.Ticks(1);
        Assert.Equal(["yard", "props/torch", "rooms/torch"], Titles());

        string[] Titles()
        {
            var strip = run.FrameOf(SceneTabs.StripId);
            return [.. run.ShownText.Where(text => strip.Contains(text.Frame.Middle.X, text.Frame.Middle.Y)).Select(text => text.Text)];
        }
    }

    [Fact]
    public void The_scene_view_has_what_the_tabs_leave()
    {
        using var run = Editor.Start(_session);
        var strip = run.FrameOf(SceneTabs.StripId);

        Assert.Equal(SceneTabs.Height, strip.Height);
        Assert.Equal(strip.Bottom, run.FrameOf("scene-view").Y);
        Assert.Equal(run.FrameOf("scene-view"), run.Game.Viewport.Pane);
    }

    private static (string?, bool?)[] Tabs(HeadlessRun<EditorGame> run)
    {
        var strip = run.FrameOf(SceneTabs.StripId);
        return [.. run.Elements.Where(element => element.Role == UiRole.Tab && strip.Contains(element.Frame.Middle.X, element.Frame.Middle.Y)).Select(tab => (tab.Label, tab.Checked))];
    }
}
