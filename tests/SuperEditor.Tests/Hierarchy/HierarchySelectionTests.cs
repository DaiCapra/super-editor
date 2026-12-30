using Super;
using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Hierarchy;

/// <summary>Selecting several entities in the hierarchy, and what's then done to all of them.</summary>
public class HierarchySelectionTests
{
    private static void ClickHolding(HierarchyHost host, Key key, string path)
    {
        host.Run.Input.Hold(key);
        host.Click(HierarchyPanel.RowId(path));
        host.Run.Input.Release(key);
        host.Run.Ticks(2);
    }

    private static bool Marked(HierarchyHost host, string path) => host.Run.Element(HierarchyPanel.RowId(path)).Checked == true;

    [Fact]
    public void A_row_keeps_its_size_and_place_while_the_mouse_is_down_on_it_and_after()
    {
        using var host = HierarchyHost.Start(yard: """{ "entities": { "near": { "transform": {} } } }""");
        var before = Name();

        host.Run.HoldAt(host.Run.FrameOf(HierarchyPanel.RowId("near")).Middle);
        host.Run.Ticks(10);
        Assert.Equal(before, Name());

        host.Run.LetGo();
        Assert.Equal("near", host.Session.Selected);
        Assert.Equal(before, Name());

        // The name in the hierarchy, which is the only one there is until it's selected and the properties have it too.
        (UiRect, float) Name()
        {
            var panel = host.Run.FrameOf("hierarchy");
            var name = host.Run.ShownText.Single(shown => shown.Text == "near" && shown.Frame.X < panel.Right);
            return (name.Frame, name.Size);
        }
    }

    [Fact]
    public void A_double_click_points_the_camera_at_an_entity_and_two_slow_clicks_do_not()
    {
        using var host = HierarchyHost.Start(yard: """
            {
              "entities": {
                "near": { "transform": {}, "model": "models/crate.glb" },
                "far": { "transform": { "position": [50, 0, 0] }, "model": "models/crate.glb" },
              },
            }
            """);
        var camera = host.Session.Camera;
        var start = camera.Pivot;
        string far = HierarchyPanel.RowId("far");

        host.Click(far);
        host.Run.Ticks(host.Run.Time.TicksPerSecond);
        host.Click(far);
        Assert.Equal(start, camera.Pivot);

        // Clicks on two rows aren't a double one either.
        host.Click(HierarchyPanel.RowId("near"));
        host.Click(far);
        Assert.Equal(start, camera.Pivot);

        host.Click(far);
        Assert.Equal(50f, camera.Pivot.X, 2);
        Assert.Equal("far", host.Session.Selected);
    }

    [Fact]
    public void A_double_click_inside_a_placed_scene_points_the_camera_at_what_was_clicked()
    {
        using var host = HierarchyHost.Start(yard: """{ "entities": { "torch": { "scene": "torch" } } }""");
        host.Project.Write("torch", """
            {
              "entities": {
                "top": {
                  "transform": {},
                  "model": "models/crate.glb",
                  "children": { "flame": { "transform": { "position": [0, 30, 0] }, "model": "models/crate.glb" } },
                },
              },
            }
            """);
        host.Run.Ticks(40);
        host.Session.Toggle("torch");
        host.Run.Ticks(2);

        host.Click(HierarchyPanel.RowId("torch//flame"));
        host.Click(HierarchyPanel.RowId("torch//flame"));

        Assert.InRange(host.Session.Camera.Pivot.Y, 29f, 32f);
        Assert.Equal("torch//flame", host.Session.Selected);
    }

    [Fact]
    public void A_click_with_Shift_selects_every_row_from_the_last_one_clicked()
    {
        using var host = HierarchyHost.Start();
        host.Click(HierarchyPanel.RowId("door"));

        ClickHolding(host, Key.LeftShift, "zone");
        Assert.Equal(["door", "door/handle", "zone"], host.Session.Selection);
        Assert.Equal("zone", host.Session.Selected);
        Assert.True(Marked(host, "door/handle"));
        Assert.False(Marked(host, "crate-4"));
        Assert.True(host.Shows("3 entities selected"));

        // Another one goes from the same row, the other way too.
        ClickHolding(host, Key.RightShift, "crate-4");
        Assert.Equal(["crate-4", "door"], host.Session.Selection);

        host.Click(HierarchyPanel.RowId("zone"));
        Assert.Equal(["zone"], host.Session.Selection);
    }

    [Fact]
    public void A_click_with_Ctrl_adds_a_row_to_the_selected_ones_or_takes_it_out()
    {
        using var host = HierarchyHost.Start("crate-4");

        ClickHolding(host, Key.LeftControl, "zone");
        Assert.Equal(["crate-4", "zone"], host.Session.Selection);
        Assert.Equal("zone", host.Session.Selected);

        ClickHolding(host, Key.LeftControl, "zone");
        Assert.Equal(["crate-4"], host.Session.Selection);
        Assert.Equal("crate-4", host.Session.Selected);

        ClickHolding(host, Key.LeftControl, "crate-4");
        Assert.Empty(host.Session.Selection);
        Assert.Null(host.Session.Selected);
    }

    [Fact]
    public void Ctrl_A_selects_every_row_and_Escape_none()
    {
        using var host = HierarchyHost.Start("door");

        host.PressWithControl(Key.A);
        Assert.Equal(["crate-4", "door", "door/handle", "zone"], host.Session.Selection);
        Assert.Equal("door", host.Session.Selected);
        Assert.Equal(["crate-4", "door", "zone"], host.Session.SelectedTops);

        host.Press(Key.Escape);
        Assert.Empty(host.Session.Selection);
    }

    [Fact]
    public void Shift_with_the_arrows_selects_as_far_as_they_go()
    {
        using var host = HierarchyHost.Start("door");

        host.Run.PressWith(Key.LeftShift, Key.Down);
        host.Run.PressWith(Key.LeftShift, Key.Down);
        Assert.Equal(["door", "door/handle", "zone"], host.Session.Selection);

        host.Run.PressWith(Key.LeftShift, Key.Up);
        Assert.Equal(["door", "door/handle"], host.Session.Selection);

        host.Press(Key.Up);
        Assert.Equal(["door"], host.Session.Selection);
    }

    [Fact]
    public void Delete_removes_all_the_selected_entities_and_one_undo_brings_them_back()
    {
        using var host = HierarchyHost.Start();
        host.Session.SelectAll();
        ClickHolding(host, Key.LeftControl, "zone");

        host.Press(Key.Delete);
        Assert.Equal(["zone"], host.Rows);
        Assert.Empty(host.Session.Selection);

        host.PressWithControl(Key.Z);
        Assert.Equal(HierarchyHost.Yard, host.Text);
    }

    [Fact]
    public void Ctrl_D_copies_each_selected_entity_and_selects_the_copies()
    {
        using var host = HierarchyHost.Start("crate-4");
        ClickHolding(host, Key.LeftControl, "zone");

        host.PressWithControl(Key.D);

        Assert.Equal(["crate-4", "crate-5", "door", "door/handle", "zone", "zone-2"], host.Rows);
        Assert.Equal(["crate-5", "zone-2"], host.Session.Selection);
    }

    [Fact]
    public void Dragging_one_of_the_selected_entities_takes_the_others_along()
    {
        using var host = HierarchyHost.Start("crate-4");
        ClickHolding(host, Key.LeftControl, "zone");

        host.Drag("zone", "door");
        Assert.Equal(["door", "door/crate-4", "door/handle", "door/zone"], host.Rows);
        Assert.Equal(["door/crate-4", "door/zone"], host.Session.Selection);

        // One that isn't selected goes alone.
        host.Drag("door/handle", null);
        Assert.Equal(["door", "door/crate-4", "door/zone", "handle"], host.Rows);
        Assert.Equal(["handle"], host.Session.Selection);
    }

    [Fact]
    public void The_menu_on_a_selected_row_is_of_all_the_selected_ones_and_on_another_row_of_that_one()
    {
        using var host = HierarchyHost.Start("crate-4", new NotingRunner());
        ClickHolding(host, Key.LeftControl, "zone");

        host.Pick("zone", "Delete 2 entities");
        host.Pick("door", "Delete");

        Assert.Equal(["scene remove yard [\"crate-4\", \"zone\"]", "scene remove yard door"], host.Commands.Lines);
    }

    [Fact]
    public void A_rename_by_someone_else_leaves_the_others_selected()
    {
        using var host = HierarchyHost.Start("crate-4");
        ClickHolding(host, Key.LeftControl, "zone");

        host.Game.Commands.Run("scene rename yard crate-4 box");
        host.Run.Ticks(3);
        Assert.Equal(["box", "zone"], host.Session.Selection);

        host.Project.Write("yard", """{ "entities": { "box": {} } }""");
        host.Run.Ticks(40);
        Assert.Equal(["box"], host.Session.Selection);
        Assert.Equal("box", host.Session.Selected);
    }
}
