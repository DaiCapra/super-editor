using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Hierarchy;
using SuperEditor.SceneView;
using SuperEditor.Tests.SceneView;

namespace SuperEditor.Tests;

public sealed class EditorGameTests : IDisposable
{
    /// <summary>
    /// Three crates in a row in front of the camera the tests set, one of them hidden behind another, and a door with a
    /// handle for the hierarchy to fold.
    /// </summary>
    private const string Yard = """
        {
          "entities": {
            "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
            "behind": { "transform": { "position": [0, 0, -5] }, "model": "models/crate.glb" },
            "aside": { "transform": { "position": [3, 0, 0] }, "model": "models/crate.glb" },
            "door": {
              "transform": { "position": [-40, 0, 0] },
              "children": { "handle": { "transform": { "position": [0, 1, 0] }, "model": "models/handle.glb" } },
            },
          },
        }
        """;

    private readonly SceneViewHost<EditorGame> _host = SceneViewHost.StartEditor(yard: Yard);

    private HeadlessRun<EditorGame> Run => _host.Run;

    private SceneSession Session => _host.Session;

    private SceneCamera Camera => _host.Camera;

    public void Dispose() => _host.Dispose();

    [Fact]
    public void Shows_the_scene_view_between_the_hierarchy_and_the_properties_and_between_the_title_bar_and_the_status_bar()
    {
        var bar = Run.FrameOf("title-bar");
        var hierarchy = Run.FrameOf("hierarchy");
        var view = Run.FrameOf("scene-view");
        var properties = Run.FrameOf("properties");
        var status = Run.FrameOf("status-bar");

        Assert.Equal(0f, hierarchy.X);
        Assert.Equal(EditorLayout.HierarchyWidth, hierarchy.Width);
        Assert.True(bar.Bottom <= hierarchy.Y, "The title bar should be above the hierarchy.");

        // The status bar runs the window's whole width along its bottom edge, under both.
        Assert.Equal(0f, status.X);
        Assert.Equal(Run.ScreenSize.X, status.Width);
        Assert.Equal(StatusBar.Height, status.Height);
        Assert.Equal(Run.ScreenSize.Y, status.Bottom);
        Assert.Equal(status.Y - EditorLayout.Line, hierarchy.Bottom);

        // The scene view reads the mouse from the panels' places, so those must be where it's drawn.
        Assert.Equal(UsualLayout.SceneView(Run.ScreenSize.X, Run.ScreenSize.Y), view);
        Assert.Equal(view, Run.Game.Viewport.Pane);
        Assert.Equal(status.Y - EditorLayout.Line, view.Bottom);
        Assert.True(hierarchy.Right <= view.X);

        // The properties are as tall as the hierarchy, at the window's right edge.
        Assert.Equal(EditorLayout.PropertiesWidth, properties.Width);
        Assert.Equal(Run.ScreenSize.X, properties.Right);
        Assert.Equal(view.Right + EditorLayout.Line, properties.X);
        Assert.Equal((hierarchy.Y, hierarchy.Bottom), (properties.Y, properties.Bottom));
    }

    [Fact]
    public void Gives_the_log_room_under_the_three_parts_while_it_shows_and_the_scene_view_follows()
    {
        var before = Run.FrameOf("scene-view");

        Run.Game.Panels.ShowLog(true);
        Run.Ticks(2);

        var view = Run.FrameOf("scene-view");
        var log = Run.FrameOf("log");
        var status = Run.FrameOf("status-bar");
        Assert.Equal(UsualLayout.SceneView(Run.ScreenSize.X, Run.ScreenSize.Y, bottomOpen: true), view);
        Assert.Equal(view, Run.Game.Viewport.Pane);
        Assert.Equal(before.Height - EditorLayout.LogHeight - EditorLayout.Line, view.Height);
        Assert.Equal((0f, Run.ScreenSize.X, EditorLayout.LogHeight - UsualLayout.Tabs), (log.X, log.Width, log.Height));
        Assert.Equal(view.Bottom + EditorLayout.Line + UsualLayout.Tabs, log.Y);
        Assert.Equal(status.Y - EditorLayout.Line, log.Bottom);
        Assert.Equal(view.Bottom, Run.FrameOf("hierarchy").Bottom);
        Assert.Equal(view.Bottom, Run.FrameOf("properties").Bottom);

        Run.Game.Panels.ShowLog(false);
        Run.Ticks(2);

        Assert.Equal(before, Run.FrameOf("scene-view"));
        Assert.False(Run.Has("log"));
    }

    [Fact]
    public void Says_that_no_scene_is_open_when_it_is_started_with_nothing()
    {
        using var run = Editor.Start();

        Assert.Equal(2, run.ShownText.Count(shown => shown.Text == "No scene open."));
        Assert.DoesNotContain(run.Elements, element => element.Role == UiRole.Option);
    }

    [Fact]
    public void Says_where_scenes_go_in_a_project_that_has_none_and_shows_the_first_one_made()
    {
        using var project = new TempProject();
        using var run = Editor.Start(project.Open());

        Assert.Equal(2, run.ShownText.Count(shown => shown.Text == "No scenes."));
        Assert.Contains(run.ShownText, shown => shown.Text.Contains(project.Scenes));

        project.Write("yard", Yard);
        run.Ticks(130);

        Assert.True(run.Shows("yard"));
        Assert.True(run.Shows("near"));
        Assert.False(run.Shows("No scenes."));
    }

    [Fact]
    public void Lists_the_scenes_entities_with_each_child_under_its_parent_and_further_in()
    {
        var rows = Run.Elements.Where(element => element.Role == UiRole.Option).ToList();
        Assert.Equal(["aside", "behind", "door", "handle", "near"], rows.Select(row => row.Label));
        Assert.All(rows, row => Assert.False(row.Checked));
        Assert.Equal(rows.OrderBy(row => row.Frame.Y).Select(row => row.Label), rows.Select(row => row.Label));

        var door = Run.ShownText.Single(shown => shown.Text == "door");
        var handle = Run.ShownText.Single(shown => shown.Text == "handle");
        Assert.True(handle.Frame.X > door.Frame.X, "A child's name should start further in than its parent's.");
        Assert.True(Run.Shows("yard"), "The title bar should say which scene is open.");
        Assert.True(Run.Shows("Scene"), "The scene view should say it shows the file, not a running game.");
    }

    [Fact]
    public void Selects_the_entity_whose_row_is_clicked()
    {
        Run.Click(HierarchyPanel.RowId("door/handle"));

        Assert.Equal("door/handle", Session.Selected);
        Assert.True(Run.Element(HierarchyPanel.RowId("door/handle")).Checked);
        Assert.False(Run.Element(HierarchyPanel.RowId("door")).Checked);

        Run.Click(HierarchyPanel.RowId("near"));

        Assert.Equal("near", Session.Selected);
        Assert.False(Run.Element(HierarchyPanel.RowId("door/handle")).Checked);
    }

    [Fact]
    public void Hides_and_shows_an_entitys_children_from_its_arrow_without_selecting_it()
    {
        Assert.True(Run.Element(HierarchyPanel.ArrowId("door")).Checked);

        Run.Click(HierarchyPanel.ArrowId("door"));

        Assert.Null(Session.Selected);
        Assert.False(Run.Element(HierarchyPanel.ArrowId("door")).Checked);
        Assert.False(Run.Has(HierarchyPanel.RowId("door/handle")));
        Assert.False(Run.Shows("handle"));

        Run.Click(HierarchyPanel.ArrowId("door"));

        Assert.True(Run.Shows("handle"));
    }

    [Fact]
    public void Steps_through_the_hierarchy_with_the_arrow_keys()
    {
        Run.Press(Key.Down, Key.Down);
        Assert.Equal("behind", Session.Selected);

        Run.Press(Key.Up);
        Assert.Equal("aside", Session.Selected);

        Run.Press(Key.Escape);
        Assert.Null(Session.Selected);
    }

    [Fact]
    public void Selects_what_is_clicked_in_the_scene_view_and_marks_its_row()
    {
        _host.ClickAt(new Vector3(3f, 0.5f, 0f));
        Assert.Equal("aside", Session.Selected);
        Assert.True(Run.Element(HierarchyPanel.RowId("aside")).Checked);

        // The crate behind the near one is hidden by it, so a click there is on the near one.
        _host.ClickAt(new Vector3(0f, 0.5f, -5f));
        Assert.Equal("near", Session.Selected);

        _host.ClickAt(new Vector3(-3f, 0.5f, 0f));
        Assert.Null(Session.Selected);
    }

    [Fact]
    public void Does_not_pick_through_the_hierarchy()
    {
        // A click on nothing in the scene view lets the selection go. One on the hierarchy's empty part doesn't.
        Session.Select("aside");
        var hierarchy = Run.FrameOf("hierarchy");
        Run.ClickAt(new Vector2(hierarchy.X + hierarchy.Width / 2f, hierarchy.Bottom - 20f));
        Assert.Equal("aside", Session.Selected);
    }

    [Fact]
    public void Opens_the_way_to_an_entity_picked_in_the_scene_view()
    {
        Session.Toggle("door");
        Camera.LookAt(new Vector3(-40f, 1.5f, 0f), 6f);
        Run.Ticks(2);
        Assert.False(Run.Shows("handle"));

        _host.ClickAt(new Vector3(-40f, 1.5f, 0f));

        Assert.Equal("door/handle", Session.Selected);
        Assert.True(Run.Element(HierarchyPanel.RowId("door/handle")).Checked);
    }

    [Fact]
    public void Scrolls_the_hierarchy_to_an_entity_picked_in_the_scene_view_each_time_it_is_picked()
    {
        var crates = Enumerable.Range(1, 120).Select(i => $"\"crate-{i}\": {{ \"transform\": {{ \"position\": [{i * 3}, 0, 0] }}, \"model\": \"models/crate.glb\" }}");
        using var host = SceneViewHost.StartEditor(yard: "{ \"entities\": { " + string.Join(", ", crates) + " } }");
        host.Camera.LookAt(new Vector3(300f, 0.5f, 0f), 10f);
        host.Run.Ticks(2);
        string row = HierarchyPanel.RowId("crate-100");
        var list = host.Run.FrameOf("hierarchy");
        Assert.False(host.Has(row));

        PickAndSeeItsRow();
        Assert.Equal("crate-100", host.Session.Selected);

        // Scrolled away by hand, it comes back when the same crate is picked again.
        host.Run.Wheel(new Vector2(list.X + 100f, list.Y + 200f), 40f);
        Assert.False(
            host.Run.Elements.FirstOrDefault(element => Equals(element.Id, row)) is { } gone && gone.Frame.Y >= list.Y && gone.Frame.Bottom <= list.Bottom,
            "The wheel should have scrolled the row out of sight.");
        PickAndSeeItsRow();

        void PickAndSeeItsRow()
        {
            host.ClickAt(new Vector3(300f, 0.5f, 0f));
            host.Run.Ticks(3);
            Assert.InRange(host.Run.Element(row).Frame.Y, list.Y, list.Bottom - HierarchyPanel.RowHeight);
        }
    }

    [Fact]
    public void Turns_round_the_pivot_with_alt_and_the_left_button_and_picks_nothing()
    {
        var mouse = Run.Service<Input>().Mouse;
        var pivot = Camera.Pivot;
        var crate = _host.OnScreen(new Vector3(3f, 0.5f, 0f));

        Run.Input.Hold(Key.LeftAlt);
        Run.HoldAt(crate);
        Assert.True(mouse.Locked, "The mouse should be held while the camera turns, so a turn doesn't end at the screen's edge.");
        _host.MoveTo(crate + new Vector2(40f, 20f), ticks: 2);
        Assert.True(Camera.Yaw < 0f, "Dragging right should turn the camera round to the left.");
        Assert.True(Camera.Pitch > 0f, "Dragging down should lift the camera.");
        Assert.Equal(pivot, Camera.Pivot);
        Assert.Equal(10f, Camera.Distance);

        // It goes on turning when Alt is let go first.
        float yaw = Camera.Yaw;
        Run.Input.Release(Key.LeftAlt);
        _host.MoveTo(crate + new Vector2(80f, 20f), ticks: 2);
        Assert.True(Camera.Yaw < yaw);
        Assert.Equal(pivot, Camera.Pivot);

        _host.LetGo();
        Assert.False(mouse.Locked);
        Assert.Null(Session.Selected);
    }

    [Fact]
    public void Slides_with_alt_ctrl_and_the_left_button_and_zooms_with_alt_and_the_right_one()
    {
        Run.Input.Hold(Key.LeftAlt);
        _host.Drag(MouseButton.Right, new Vector2(60f, 0f));
        float near = Camera.Distance;
        Assert.True(near < 10f, "Dragging right should zoom in.");
        _host.Drag(MouseButton.Right, new Vector2(0f, -120f));
        Assert.True(Camera.Distance > near, "Dragging up should zoom out.");
        Assert.Equal(new Vector3(0f, 0.5f, 0f), Camera.Pivot);
        Assert.Equal(0f, Camera.Yaw);

        Run.Input.Hold(Key.LeftControl);
        _host.Drag(MouseButton.Left, new Vector2(80f, 0f));
        Assert.True(Camera.Pivot.X < 0f);
        Assert.Equal(0f, Camera.Yaw);
        Assert.Null(Session.Selected);
    }

    [Fact]
    public void Puts_what_the_middle_button_clicks_in_the_middle_and_leaves_the_camera_for_a_click_on_nothing()
    {
        var pivot = Camera.Pivot;
        Run.HoldAt(_host.Middle - new Vector2(0f, 200f), MouseButton.Middle);
        _host.LetGo(MouseButton.Middle);
        Assert.Equal(pivot, Camera.Pivot);

        Run.HoldAt(_host.OnScreen(new Vector3(3f, 0.5f, 0f)), MouseButton.Middle);
        _host.LetGo(MouseButton.Middle);
        Assert.InRange(Camera.Pivot.X, 2.4f, 3.6f);
        Assert.Equal(0f, Camera.Yaw);
        Assert.Null(Session.Selected);
    }

    [Fact]
    public void Zooms_to_the_cursor_with_alt_and_the_wheel()
    {
        Run.Input.Hold(Key.LeftAlt);
        Run.Wheel(_host.OnScreen(new Vector3(3f, 0.5f, 0f)), 2f);

        Assert.True(Camera.Distance < 10f);
        Assert.True(Camera.Pivot.X > 0.1f, "The camera should have gone towards the crate under the cursor.");
    }

    [Fact]
    public void Slides_the_camera_with_the_middle_button_and_zooms_with_the_wheel()
    {
        _host.Drag(MouseButton.Middle, new Vector2(80f, 0f));

        Assert.True(Camera.Pivot.X < 0f, "Dragging right should slide the camera left, so the scene follows the hand.");
        Assert.Equal(10f, Camera.Distance);

        Run.Input.Scroll(2f);
        Run.Ticks(2);
        Assert.Equal(10f * 0.85f * 0.85f, Camera.Distance, 3);
    }

    [Fact]
    public void Looks_round_with_the_right_button_and_flies_while_that_button_is_held()
    {
        var eye = Camera.Position;

        Run.HoldAt(_host.Middle, MouseButton.Right);
        Assert.True(Run.Service<Input>().Mouse.Locked, "The mouse should be held while looking round.");
        _host.MoveTo(_host.Middle + new Vector2(40f, 0f), ticks: 2);

        Assert.True(Vector3.Distance(eye, Camera.Position) < 1e-3f, "Looking round shouldn't move the camera.");
        Assert.True(Camera.Pivot.X > 0f, "Moving the mouse right should turn the view right.");

        // W flies the way the camera looks, which is no longer straight down -z.
        Run.Input.Hold(Key.W);
        Run.Ticks(30);
        var flown = Camera.Position - eye;
        Assert.True(flown.Z < -1f, $"W should have flown the camera forwards, and it moved {flown}.");
        Assert.True(flown.X > 0f);

        // It glides to a stop once the button is let go, though the key is still down.
        var released = Camera.Position;
        _host.LetGo(MouseButton.Right);
        Assert.False(Run.Service<Input>().Mouse.Locked);
        Run.Ticks(60);
        var parked = Camera.Position;
        Assert.InRange(Vector3.Distance(released, parked), 0.1f, 3f);
        Run.Ticks(5);
        Assert.Equal(parked, Camera.Position);
    }

    [Fact]
    public void Sets_the_fly_speed_with_the_wheel_while_looking_round_and_shows_it_for_a_moment()
    {
        int revision = Run.Game.Settings.Revision;
        Run.HoldAt(_host.Middle, MouseButton.Right);
        Run.Input.Scroll(2f);
        Run.Ticks(2);

        Assert.Equal(1.5f, Run.Game.Settings.Values.FlySpeed);
        Assert.True(Run.Game.Settings.Revision > revision, "The speed should be kept.");
        Assert.Equal(10f, Camera.Distance);
        Assert.True(_host.Has(SceneViewPane.FlySpeedId));

        Run.Input.Scroll(-100f);
        Run.Ticks(2);
        Assert.Equal(0.25f, Run.Game.Settings.Values.FlySpeed);

        Run.Ticks(2 * Run.Time.TicksPerSecond);
        Assert.False(_host.Has(SceneViewPane.FlySpeedId));
    }

    [Fact]
    public void Frames_the_selection_with_f()
    {
        Session.Select("door/handle");
        var before = Camera.Pivot;

        Run.Ticks(3);
        Assert.Equal(before, Camera.Pivot);

        Run.Press(Key.F);

        Assert.Equal(new Vector3(-40f, 1.5f, 0f), Camera.Pivot);
    }

    [Fact]
    public void Shows_a_change_to_the_scenes_file_without_being_asked()
    {
        int builds = Run.Game.Viewport.Game!.Builds;

        _host.Project.Write("yard", Yard.Replace("\"aside\"", "\"barrel\""));
        Run.Ticks(40);

        Assert.True(Run.Shows("barrel"));
        Assert.False(Run.Shows("aside"));
        Assert.Equal(builds + 1, Run.Game.Viewport.Game!.Builds);
    }

    [Fact]
    public void Shows_what_is_wrong_with_the_file_over_the_scene_view()
    {
        Assert.DoesNotContain(Run.ShownText, shown => shown.Text.StartsWith("yard.scene:"));

        _host.Project.Write("yard", "{ \"entities\": {");
        Run.Ticks(40);

        Assert.Contains(Run.ShownText, shown => shown.Text.StartsWith("yard.scene:1: "));
        Assert.True(Run.Shows("near"), "The last scene that could be read should still show.");
    }

    [Fact]
    public void Gives_the_picture_the_scene_views_new_size_on_the_next_tick_and_keeps_the_game_in_it()
    {
        var viewport = Run.Game.Viewport;
        var (first, game) = (viewport.Image!, viewport.Game!);
        int builds = game.Builds;
        Assert.Equal(1, viewport.Pictures);
        Assert.Equal((int)Run.FrameOf("scene-view").Width, first.Width);

        Run.Ticks(SceneViewport.ResizeEvery * 2);
        Assert.Equal(1, viewport.Pictures);

        // Twice the interface scale halves the window in interface units, so the view has other pixels to fill.
        Run.UiScale = 2f;
        Run.Ticks(1);
        Assert.Equal(2, viewport.Pictures);
        Assert.Same(game, viewport.Game);
        Assert.Equal(builds, game.Builds);
        Assert.Equal((int)MathF.Round(viewport.Pane.Width * 2f), viewport.Image!.Width);
        Assert.Equal((int)MathF.Round(viewport.Pane.Height * 2f), viewport.Image.Height);
        Assert.Equal(viewport.Pane, Run.FrameOf("scene-view"));
    }

    [Fact]
    public void Gives_the_picture_a_size_now_and_then_while_the_scene_view_keeps_changing_and_the_last_one_soon_after()
    {
        var viewport = Run.Game.Viewport;
        Run.Ticks(10);

        // Another size on each of fifteen ticks, as a drag of an edge gives it: the first and the thirteenth are taken.
        var taken = new List<int>();
        for (int i = 1; i <= 15; i++)
        {
            int before = viewport.Pictures;
            Run.UiScale = 1f + i * 0.05f;
            Run.Ticks(1);
            if (viewport.Pictures > before)
            {
                taken.Add(i);
            }
        }

        Assert.Equal([1, 13], taken);

        Run.Ticks(3);
        Assert.Equal(3, viewport.Pictures);
        Run.Ticks(1);
        Assert.Equal(4, viewport.Pictures);
        Assert.Equal((int)MathF.Round(viewport.Pane.Width * 1.75f), viewport.Image!.Width);
        Assert.Equal((int)MathF.Round(viewport.Pane.Height * 1.75f), viewport.Image.Height);
    }
}
