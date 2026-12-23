using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Hierarchy;
using SuperEditor.SceneView;
using static SuperEditor.Tests.RunHelp;

namespace SuperEditor.Tests;

public class EditorGameTests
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

    private static TempProject Project() => TempProject.With(("yard", Yard));

    /// <summary>Puts the camera level with the crates' middles, ten units in front of the near one.</summary>
    private static void LookAtTheCrates(SceneSession session) => LookAt(session, new Vector3(0f, 0.5f, 0f), 10f);

    private static bool Shows(HeadlessRun<EditorGame> run, string text) => run.ShownText.Any(shown => shown.Text == text);

    [Fact]
    public void Shows_the_scene_view_between_the_hierarchy_and_the_properties_and_between_the_title_bar_and_the_status_bar()
    {
        using var project = Project();
        using var run = Editor.Start(project.Open());

        var bar = run.FrameOf("title-bar");
        var hierarchy = run.FrameOf("hierarchy");
        var view = run.FrameOf("scene-view");
        var properties = run.FrameOf("properties");
        var status = run.FrameOf("status-bar");

        Assert.Equal(0f, hierarchy.X);
        Assert.Equal(EditorLayout.HierarchyWidth, hierarchy.Width);
        Assert.True(bar.Bottom <= hierarchy.Y, "The title bar should be above the hierarchy.");

        // The status bar runs the window's whole width along its bottom edge, under both.
        Assert.Equal(0f, status.X);
        Assert.Equal(run.ScreenSize.X, status.Width);
        Assert.Equal(StatusBar.Height, status.Height);
        Assert.Equal(run.ScreenSize.Y, status.Bottom);
        Assert.Equal(status.Y - EditorLayout.Line, hierarchy.Bottom);

        // The scene view reads the mouse from the sizes in EditorLayout, so those must be where it's drawn.
        Assert.Equal(EditorLayout.SceneView(run.ScreenSize.X, run.ScreenSize.Y), view);
        Assert.Equal(view, run.Game.Viewport.Pane);
        Assert.Equal(status.Y - EditorLayout.Line, view.Bottom);
        Assert.True(hierarchy.Right <= view.X);

        // The properties are as tall as the hierarchy, at the window's right edge.
        Assert.Equal(EditorLayout.PropertiesWidth, properties.Width);
        Assert.Equal(run.ScreenSize.X, properties.Right);
        Assert.Equal(view.Right + EditorLayout.Line, properties.X);
        Assert.Equal((hierarchy.Y, hierarchy.Bottom), (properties.Y, properties.Bottom));
    }

    [Fact]
    public void Gives_the_log_room_under_the_three_parts_while_it_shows_and_the_scene_view_follows()
    {
        using var project = Project();
        using var run = Editor.Start(project.Open());
        var before = run.FrameOf("scene-view");

        run.Game.Panels.ShowLog(true);
        run.Ticks(2);

        var view = run.FrameOf("scene-view");
        var log = run.FrameOf("log");
        var status = run.FrameOf("status-bar");
        Assert.Equal(EditorLayout.SceneView(run.ScreenSize.X, run.ScreenSize.Y, logOpen: true), view);
        Assert.Equal(view, run.Game.Viewport.Pane);
        Assert.Equal(before.Height - EditorLayout.LogHeight - EditorLayout.Line, view.Height);
        Assert.Equal((0f, run.ScreenSize.X, EditorLayout.LogHeight), (log.X, log.Width, log.Height));
        Assert.Equal(view.Bottom + EditorLayout.Line, log.Y);
        Assert.Equal(status.Y - EditorLayout.Line, log.Bottom);
        Assert.Equal(view.Bottom, run.FrameOf("hierarchy").Bottom);
        Assert.Equal(view.Bottom, run.FrameOf("properties").Bottom);

        run.Game.Panels.ShowLog(false);
        run.Ticks(2);

        Assert.Equal(before, run.FrameOf("scene-view"));
        Assert.DoesNotContain(run.Elements, element => Equals(element.Id, "log"));
    }

    [Fact]
    public void Has_none_of_the_panes_it_started_with()
    {
        using var project = Project();
        using var run = Editor.Start(project.Open());

        foreach (string title in new[] { "Project", "Document" })
        {
            Assert.False(Shows(run, title), $"The {title} pane should be gone.");
        }

        Assert.True(Shows(run, "Hierarchy"));
    }

    [Fact]
    public void Says_that_no_scene_is_open_when_it_is_started_with_nothing()
    {
        using var run = Editor.Start();

        Assert.Equal(2, run.ShownText.Count(shown => shown.Text == "No scene is open."));
        Assert.DoesNotContain(run.Elements, element => element.Role == UiRole.Option);
    }

    [Fact]
    public void Says_where_scenes_go_in_a_project_that_has_none_and_shows_the_first_one_made()
    {
        using var project = new TempProject();
        using var run = Editor.Start(project.Open());

        Assert.Equal(2, run.ShownText.Count(shown => shown.Text == "This project has no scenes yet."));
        Assert.Contains(run.ShownText, shown => shown.Text.Contains(project.Scenes));

        project.Write("yard", Yard);
        run.Ticks(130);

        Assert.True(Shows(run, "yard"));
        Assert.True(Shows(run, "near"));
        Assert.False(Shows(run, "This project has no scenes yet."));
    }

    [Fact]
    public void Lists_the_scenes_entities_with_each_child_under_its_parent_and_further_in()
    {
        using var project = Project();
        using var run = Editor.Start(project.Open());

        var rows = run.Elements.Where(element => element.Role == UiRole.Option).ToList();
        Assert.Equal(["aside", "behind", "door", "handle", "near"], rows.Select(row => row.Label));
        Assert.All(rows, row => Assert.False(row.Checked));
        Assert.Equal(rows.OrderBy(row => row.Frame.Y).Select(row => row.Label), rows.Select(row => row.Label));

        var door = run.ShownText.Single(shown => shown.Text == "door");
        var handle = run.ShownText.Single(shown => shown.Text == "handle");
        Assert.True(handle.Frame.X > door.Frame.X, "A child's name should start further in than its parent's.");
        Assert.True(Shows(run, "yard"), "The scene view should say which scene it shows.");
        Assert.True(Shows(run, "Scene"), "The scene view should say it shows the file, not a running game.");
    }

    [Fact]
    public void Selects_the_entity_whose_row_is_clicked()
    {
        using var project = Project();
        var session = project.Open();
        using var run = Editor.Start(session);

        Click(run, HierarchyPanel.RowId("door/handle"));

        Assert.Equal("door/handle", session.Selected);
        Assert.True(run.Element(HierarchyPanel.RowId("door/handle")).Checked);
        Assert.False(run.Element(HierarchyPanel.RowId("door")).Checked);

        Click(run, HierarchyPanel.RowId("near"));

        Assert.Equal("near", session.Selected);
        Assert.False(run.Element(HierarchyPanel.RowId("door/handle")).Checked);
    }

    [Fact]
    public void Hides_and_shows_an_entitys_children_from_its_arrow_without_selecting_it()
    {
        using var project = Project();
        var session = project.Open();
        using var run = Editor.Start(session);
        Assert.True(run.Element(HierarchyPanel.ArrowId("door")).Checked);

        Click(run, HierarchyPanel.ArrowId("door"));

        Assert.Null(session.Selected);
        Assert.False(run.Element(HierarchyPanel.ArrowId("door")).Checked);
        Assert.DoesNotContain(run.Elements, element => Equals(element.Id, HierarchyPanel.RowId("door/handle")));
        Assert.False(Shows(run, "handle"));

        Click(run, HierarchyPanel.ArrowId("door"));

        Assert.True(Shows(run, "handle"));
    }

    [Fact]
    public void Steps_through_the_hierarchy_with_the_arrow_keys()
    {
        using var project = Project();
        var session = project.Open();
        using var run = Editor.Start(session);

        run.Input.Press(Key.Down);
        run.Ticks(2);
        run.Input.Press(Key.Down);
        run.Ticks(2);
        Assert.Equal("behind", session.Selected);

        run.Input.Press(Key.Up);
        run.Ticks(2);
        Assert.Equal("aside", session.Selected);

        run.Input.Press(Key.Escape);
        run.Ticks(2);
        Assert.Null(session.Selected);
    }

    [Fact]
    public void Opens_another_scene_from_the_menu_and_keeps_the_arrow_keys_for_the_menu_while_it_is_open()
    {
        using var project = Project();
        project.Write("props/torch", """{ "entities": { "flame": { "transform": {}, "model": "models/flame.glb" } } }""");
        var session = project.Open();
        using var run = Editor.Start(session);
        Assert.Equal("yard", session.Name);

        Click(run, "scenes");
        var items = run.Elements.Where(element => element.Role == UiRole.MenuItem).ToList();
        Assert.Equal(["props/torch", "yard"], items.Select(item => item.Label));
        Assert.Equal([false, true], items.Select(item => item.Checked));

        run.Input.Press(Key.Down);
        run.Ticks(3);
        Assert.Null(session.Selected);

        ClickAt(run, Middle(items[0].Frame));

        Assert.Equal("props/torch", session.Name);
        Assert.True(Shows(run, "flame"));
        Assert.False(Shows(run, "near"));
        Assert.DoesNotContain(run.Elements, element => element.Role == UiRole.MenuItem);
    }

    [Fact]
    public void Selects_what_is_clicked_in_the_scene_view_and_marks_its_row()
    {
        using var project = Project();
        var session = project.Open();
        LookAtTheCrates(session);
        using var run = Editor.Start(session);

        ClickAt(run, OnScreen(run, session, new Vector3(3f, 0.5f, 0f)));
        Assert.Equal("aside", session.Selected);
        Assert.True(run.Element(HierarchyPanel.RowId("aside")).Checked);

        // The crate behind the near one is hidden by it, so a click there is on the near one.
        ClickAt(run, OnScreen(run, session, new Vector3(0f, 0.5f, -5f)));
        Assert.Equal("near", session.Selected);

        ClickAt(run, OnScreen(run, session, new Vector3(-3f, 0.5f, 0f)));
        Assert.Null(session.Selected);
    }

    [Fact]
    public void Does_not_pick_through_the_hierarchy_or_when_the_mouse_was_dragged()
    {
        using var project = Project();
        var session = project.Open();
        LookAtTheCrates(session);
        using var run = Editor.Start(session);
        var crate = OnScreen(run, session, new Vector3(3f, 0.5f, 0f));

        // A press on the crate that's let go somewhere else was a drag, not a click.
        run.Input.MoveMouse(crate);
        run.Ticks(1);
        run.Input.Hold(MouseButton.Left);
        run.Ticks(1);
        run.Input.MoveMouse(crate + new Vector2(30f, 0f));
        run.Ticks(1);
        run.Input.Release(MouseButton.Left);
        run.Ticks(2);
        Assert.Null(session.Selected);

        // A click on nothing in the scene view lets the selection go. One on the hierarchy's empty part doesn't.
        session.Select("aside");
        var hierarchy = run.FrameOf("hierarchy");
        ClickAt(run, new Vector2(hierarchy.X + hierarchy.Width / 2f, hierarchy.Bottom - 20f));
        Assert.Equal("aside", session.Selected);
    }

    [Fact]
    public void Opens_the_way_to_an_entity_picked_in_the_scene_view()
    {
        using var project = Project();
        var session = project.Open();
        session.Toggle("door");
        LookAt(session, new Vector3(-40f, 1.5f, 0f), 6f);
        using var run = Editor.Start(session);
        Assert.False(Shows(run, "handle"));

        ClickAt(run, OnScreen(run, session, new Vector3(-40f, 1.5f, 0f)));

        Assert.Equal("door/handle", session.Selected);
        Assert.True(run.Element(HierarchyPanel.RowId("door/handle")).Checked);
    }

    [Fact]
    public void Scrolls_the_hierarchy_to_an_entity_picked_in_the_scene_view_each_time_it_is_picked()
    {
        using var project = new TempProject();
        var crates = Enumerable.Range(1, 120).Select(i => $"\"crate-{i}\": {{ \"transform\": {{ \"position\": [{i * 3}, 0, 0] }}, \"model\": \"models/crate.glb\" }}");
        project.Write("yard", "{ \"entities\": { " + string.Join(", ", crates) + " } }");
        var session = project.Open();
        LookAt(session, new Vector3(300f, 0.5f, 0f), 10f);
        using var run = Editor.Start(session);
        string row = HierarchyPanel.RowId("crate-100");
        var list = run.FrameOf("hierarchy");
        Assert.DoesNotContain(run.Elements, element => Equals(element.Id, row));

        var crate = OnScreen(run, session, new Vector3(300f, 0.5f, 0f));
        ClickAt(run, crate);
        run.Ticks(3);

        Assert.Equal("crate-100", session.Selected);
        Assert.InRange(run.Element(row).Frame.Y, list.Y + HierarchyPanel.HeaderHeight, list.Bottom - HierarchyPanel.RowHeight);

        // Scrolled away by hand, it comes back when the same crate is picked again.
        run.Input.MoveMouse(new Vector2(list.X + 100f, list.Y + 200f));
        run.Ticks(1);
        run.Input.Scroll(40f);
        run.Ticks(3);
        Assert.False(
            run.Elements.FirstOrDefault(element => Equals(element.Id, row)) is { } gone && gone.Frame.Y >= list.Y && gone.Frame.Bottom <= list.Bottom,
            "The wheel should have scrolled the row out of sight.");

        ClickAt(run, crate);
        run.Ticks(3);

        Assert.InRange(run.Element(row).Frame.Y, list.Y + HierarchyPanel.HeaderHeight, list.Bottom - HierarchyPanel.RowHeight);
    }

    [Fact]
    public void Turns_the_camera_round_its_pivot_with_the_right_button()
    {
        using var project = Project();
        var session = project.Open();
        LookAtTheCrates(session);
        using var run = Editor.Start(session);
        var middle = OnScreen(run, session, session.Camera.Pivot);
        var mouse = run.Service<Input>().Mouse;

        run.Input.MoveMouse(middle);
        run.Ticks(1);
        run.Input.Hold(MouseButton.Right);
        run.Ticks(1);
        Assert.True(mouse.Locked, "The mouse should be held while the camera turns, so a turn doesn't end at the screen's edge.");
        run.Input.MoveMouse(middle + new Vector2(50f, 20f));
        run.Ticks(2);
        run.Input.Release(MouseButton.Right);
        run.Ticks(2);

        Assert.True(session.Camera.Yaw < 0f, "Dragging right should turn the camera round to the left.");
        Assert.True(session.Camera.Pitch > 0f, "Dragging down should lift the camera.");
        Assert.Equal(new Vector3(0f, 0.5f, 0f), session.Camera.Pivot);
        Assert.Equal(10f, session.Camera.Distance);
        Assert.Null(session.Selected);
        Assert.False(mouse.Locked);
    }

    [Fact]
    public void Only_picks_with_the_left_button_whether_alt_is_held_or_not()
    {
        using var project = Project();
        var session = project.Open();
        LookAtTheCrates(session);
        using var run = Editor.Start(session);
        var crate = OnScreen(run, session, new Vector3(3f, 0.5f, 0f));

        run.Input.Hold(Key.LeftAlt);
        run.Input.MoveMouse(crate);
        run.Ticks(1);
        run.Input.Hold(MouseButton.Left);
        run.Ticks(1);
        run.Input.MoveMouse(crate + new Vector2(60f, 25f));
        run.Ticks(2);
        run.Input.Release(MouseButton.Left);
        run.Ticks(2);

        Assert.Equal(0f, session.Camera.Yaw);
        Assert.Equal(0f, session.Camera.Pitch);
        Assert.Equal(new Vector3(0f, 0.5f, 0f), session.Camera.Pivot);

        ClickAt(run, crate);
        Assert.Equal("aside", session.Selected);
    }

    [Fact]
    public void Slides_the_camera_with_the_middle_button_and_zooms_with_the_wheel()
    {
        using var project = Project();
        var session = project.Open();
        LookAtTheCrates(session);
        using var run = Editor.Start(session);
        var middle = OnScreen(run, session, session.Camera.Pivot);

        run.Input.MoveMouse(middle);
        run.Ticks(1);
        run.Input.Hold(MouseButton.Middle);
        run.Ticks(1);
        run.Input.MoveMouse(middle + new Vector2(80f, 0f));
        run.Ticks(2);
        run.Input.Release(MouseButton.Middle);
        run.Ticks(2);

        Assert.True(session.Camera.Pivot.X < 0f, "Dragging right should slide the camera left, so the scene follows the hand.");
        Assert.Equal(10f, session.Camera.Distance);

        run.Input.Scroll(2f);
        run.Ticks(2);
        Assert.Equal(10f * 0.85f * 0.85f, session.Camera.Distance, 3);
    }

    [Fact]
    public void Looks_round_like_a_person_with_alt_and_the_right_button_and_flies_while_that_button_is_held()
    {
        using var project = Project();
        var session = project.Open();
        LookAtTheCrates(session);
        using var run = Editor.Start(session);
        var middle = OnScreen(run, session, session.Camera.Pivot);
        var eye = session.Camera.Position;

        run.Input.MoveMouse(middle);
        run.Input.Hold(Key.LeftAlt);
        run.Ticks(1);
        run.Input.Hold(MouseButton.Right);
        run.Ticks(1);
        Assert.True(run.Service<Input>().Mouse.Locked, "The mouse should be held while looking round.");
        run.Input.MoveMouse(middle + new Vector2(40f, 0f));
        run.Ticks(2);
        run.Input.Release(Key.LeftAlt);

        Assert.True(Vector3.Distance(eye, session.Camera.Position) < 1e-3f, "Looking round shouldn't move the camera.");
        Assert.True(session.Camera.Pivot.X > 0f, "Moving the mouse right should turn the view right.");

        // W flies the way the camera looks, which is no longer straight down -z.
        run.Input.Hold(Key.W);
        run.Ticks(10);
        run.Input.Release(Key.W);
        run.Input.Release(MouseButton.Right);
        run.Ticks(2);

        var flown = session.Camera.Position - eye;
        Assert.True(flown.Z < -1f, $"W should have flown the camera forwards, and it moved {flown}.");
        Assert.True(flown.X > 0f);
        Assert.False(run.Service<Input>().Mouse.Locked);

        // The keys fly only while the button is held.
        var parked = session.Camera.Position;
        run.Input.Hold(Key.W);
        run.Ticks(5);
        Assert.Equal(parked, session.Camera.Position);
    }

    [Fact]
    public void Goes_between_turning_round_the_pivot_and_looking_round_as_alt_is_pressed_and_let_go_in_one_drag()
    {
        using var project = Project();
        var session = project.Open();
        LookAtTheCrates(session);
        using var run = Editor.Start(session);
        var middle = OnScreen(run, session, session.Camera.Pivot);
        var pivot = session.Camera.Pivot;

        run.Input.MoveMouse(middle);
        run.Ticks(1);
        run.Input.Hold(MouseButton.Right);
        run.Ticks(1);
        run.Input.MoveMouse(middle + new Vector2(40f, 0f));
        run.Ticks(2);
        var eye = session.Camera.Position;
        Assert.Equal(pivot, session.Camera.Pivot);
        Assert.NotEqual(0f, session.Camera.Yaw);

        run.Input.Hold(Key.LeftAlt);
        run.Input.MoveMouse(middle + new Vector2(80f, 0f));
        run.Ticks(2);
        Assert.True(Vector3.Distance(eye, session.Camera.Position) < 1e-3f, "With Alt the camera should turn on the spot.");
        Assert.NotEqual(pivot, session.Camera.Pivot);

        pivot = session.Camera.Pivot;
        run.Input.Release(Key.LeftAlt);
        run.Input.MoveMouse(middle + new Vector2(120f, 0f));
        run.Ticks(2);
        Assert.Equal(pivot, session.Camera.Pivot);
        Assert.True(Vector3.Distance(eye, session.Camera.Position) > 0.1f, "Without Alt it should go round the pivot again.");
    }

    [Fact]
    public void Frames_the_selection_with_f()
    {
        using var project = Project();
        var session = project.Open();
        using var run = Editor.Start(session);
        session.Select("door/handle");
        var before = session.Camera.Pivot;

        run.Ticks(3);
        Assert.Equal(before, session.Camera.Pivot);

        run.Input.Press(Key.F);
        run.Ticks(2);

        Assert.Equal(new Vector3(-40f, 1.5f, 0f), session.Camera.Pivot);
    }

    [Fact]
    public void Shows_a_change_to_the_scenes_file_without_being_asked()
    {
        using var project = Project();
        var session = project.Open();
        using var run = Editor.Start(session);
        int builds = run.Game.Viewport.Game!.Builds;

        project.Write("yard", Yard.Replace("\"aside\"", "\"barrel\""));
        run.Ticks(40);

        Assert.True(Shows(run, "barrel"));
        Assert.False(Shows(run, "aside"));
        Assert.Equal(builds + 1, run.Game.Viewport.Game!.Builds);
    }

    [Fact]
    public void Shows_what_is_wrong_with_the_file_over_the_scene_view()
    {
        using var project = Project();
        var session = project.Open();
        using var run = Editor.Start(session);
        Assert.DoesNotContain(run.ShownText, shown => shown.Text.StartsWith("yard.json:"));

        project.Write("yard", "{ \"entities\": {");
        run.Ticks(40);

        Assert.Contains(run.ShownText, shown => shown.Text.StartsWith("yard.json:1: "));
        Assert.True(Shows(run, "near"), "The last scene that could be read should still show.");
    }

    [Fact]
    public void Makes_the_picture_again_at_the_new_size_once_the_scene_view_has_settled_on_one()
    {
        using var project = Project();
        var session = project.Open();
        using var run = Editor.Start(session);
        var viewport = run.Game.Viewport;
        var first = viewport.Image!;
        Assert.Equal(1, viewport.Pictures);
        Assert.Equal((int)run.FrameOf("scene-view").Width, first.Width);

        run.Ticks(SceneViewport.SettleTicks * 2);
        Assert.Equal(1, viewport.Pictures);

        // Twice the interface scale halves the window in interface units, so the view has other pixels to fill.
        run.UiScale = 2f;
        run.Ticks(SceneViewport.SettleTicks - 2);
        Assert.Same(first, viewport.Image);

        run.Ticks(6);
        Assert.Equal(2, viewport.Pictures);
        Assert.Equal((int)MathF.Round(viewport.Pane.Width * 2f), viewport.Image!.Width);
        Assert.Equal((int)MathF.Round(viewport.Pane.Height * 2f), viewport.Image.Height);
        Assert.Equal(viewport.Pane, run.FrameOf("scene-view"));
    }
}
