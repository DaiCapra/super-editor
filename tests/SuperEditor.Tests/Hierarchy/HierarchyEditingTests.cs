using Super;
using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Hierarchy;

/// <summary>What a person changes in the hierarchy, with the keys, the mouse and its menus.</summary>
public class HierarchyEditingTests
{
    [Fact]
    public void Renames_the_selected_entity_with_F2_and_Enter_and_keeps_it_selected()
    {
        using var host = HierarchyHost.Start("door");

        host.Press(Key.F2);
        Assert.True(host.Naming);
        Assert.Equal("door", host.Run.Element(HierarchyPanel.NameId).Value);

        host.Retype("archway");
        Assert.Contains("\"door\"", host.Text);
        host.Press(Key.Enter);

        Assert.False(host.Naming);
        Assert.Equal(["archway", "archway/handle", "crate-4", "zone"], host.Rows);
        Assert.Equal("archway", host.Session.Selected);
        Assert.Contains("\"opensWith\": \"archway/handle\"", host.Text);

        // The field has let go of the keyboard, so Ctrl+Z is the scene's again.
        host.PressWithControl(Key.Z);
        Assert.Equal(HierarchyHost.Yard, host.Text);
        Assert.Equal("door", host.Session.Selected);
    }

    [Fact]
    public void Escape_gives_up_a_name_and_does_nothing_else()
    {
        using var host = HierarchyHost.Start("door", new NotingRunner());

        host.Press(Key.F2);
        host.Retype("gate");
        host.Press(Key.Escape);

        Assert.False(host.Has(HierarchyPanel.NameId));
        Assert.Empty(host.Commands.Lines);
        Assert.Equal("door", host.Session.Selected);
        host.Press(Key.Escape);
        Assert.Null(host.Session.Selected);
    }

    [Fact]
    public void Takes_the_name_when_the_field_is_left()
    {
        using var host = HierarchyHost.Start("door");
        host.Press(Key.F2);
        host.Retype("gate");

        host.Click(HierarchyPanel.RowId("zone"));

        Assert.Equal(["crate-4", "gate", "gate/handle", "zone"], host.Rows);
        Assert.Equal("zone", host.Session.Selected);
    }

    [Fact]
    public void The_keys_are_the_fields_while_a_name_is_typed()
    {
        using var host = HierarchyHost.Start("door");
        host.Press(Key.F2);

        host.Press(Key.Delete);
        host.Press(Key.Down);
        host.PressWithControl(Key.D);
        host.PressWithControl(Key.Z);

        Assert.True(host.Naming);
        Assert.Equal("door", host.Session.Selected);
        Assert.Equal(HierarchyHost.Yard, host.Text);
    }

    [Fact]
    public void A_name_that_is_refused_stays_to_be_changed_and_the_status_bar_says_why()
    {
        using var host = HierarchyHost.Start("door");
        host.Press(Key.F2);
        host.Enter("zone");

        Assert.True(host.Naming);
        Assert.Equal("zone", host.Run.Element(HierarchyPanel.NameId).Value);
        Assert.Contains(host.Run.ShownText, shown => shown.Text.Contains("already", StringComparison.Ordinal));
        Assert.Equal(HierarchyHost.Yard, host.Text);

        host.Enter("gate");
        Assert.Contains("gate", host.Rows);
    }

    [Fact]
    public void Enter_on_the_same_name_or_none_runs_nothing()
    {
        using var host = HierarchyHost.Start("door", new NotingRunner());

        host.Press(Key.F2);
        host.Press(Key.Enter);
        Assert.False(host.Naming);
        host.Press(Key.F2);
        host.Enter(" ");

        Assert.False(host.Naming);
        Assert.Empty(host.Commands.Lines);
    }

    [Fact]
    public void Writes_names_with_spaces_so_the_command_reads_them_as_one()
    {
        using var host = HierarchyHost.Start("door/handle");

        host.Press(Key.F2);
        host.Enter("big handle");

        Assert.Equal("door/big handle", host.Session.Selected);
        host.PressWithControl(Key.D);
        Assert.Equal("door/big handle-2", host.Session.Selected);
    }

    [Fact]
    public void F2_in_a_property_takes_what_was_typed_there_and_then_the_name_has_the_keyboard()
    {
        using var host = HierarchyHost.Start("door");
        host.Type("transform.position.x", "3");

        host.Press(Key.F2);
        Assert.True(host.Naming);
        host.Enter("gate");

        Assert.Equal("gate", host.Session.Selected);
        Assert.Contains("\"position\": [3, 0, 0]", host.Text);
        Assert.Equal("3", host.Value("transform.position.x"));
    }

    [Fact]
    public void Stops_typing_a_name_when_the_entity_is_gone()
    {
        using var host = HierarchyHost.Start("zone");
        host.Press(Key.F2);
        host.Retype("area");

        host.Project.Write("yard", """{ "entities": { "door": {} } }""");
        host.Run.Ticks(20);

        Assert.Null(host.Session.Selected);
        Assert.False(host.Has(HierarchyPanel.NameId));
        host.Press(Key.Down);
        Assert.Equal("door", host.Session.Selected);
    }

    [Fact]
    public void Delete_removes_the_selected_entity_and_undo_brings_it_back()
    {
        using var host = HierarchyHost.Start("door");

        host.Press(Key.Delete);
        Assert.Equal(["crate-4", "zone"], host.Rows);
        Assert.Null(host.Session.Selected);

        // With nothing selected there's nothing to do.
        host.Press(Key.Delete);
        host.Press(Key.F2);
        host.PressWithControl(Key.D);
        Assert.Equal(["crate-4", "zone"], host.Rows);

        host.PressWithControl(Key.Z);
        Assert.Equal(HierarchyHost.Yard, host.Text);
    }

    [Fact]
    public void Control_D_copies_the_selected_entity_beside_it_and_selects_the_copy()
    {
        using var host = HierarchyHost.Start("crate-4");

        host.PressWithControl(Key.D);
        host.PressWithControl(Key.D);

        Assert.Equal(["crate-4", "crate-5", "crate-6", "door", "door/handle", "zone"], host.Rows);
        Assert.Equal("crate-6", host.Session.Selected);
    }

    [Fact]
    public void A_new_entity_beside_a_placed_scene_gets_a_name_that_is_free_there_too()
    {
        using var host = HierarchyHost.Start(yard: """{ "entities": { "flame": {}, "torch": { "scene": "props/torch" } } }""");
        host.Project.Write("props/torch", """{ "entities": { "entity": {}, "entity-2": {}, "flame": {} } }""");
        host.Run.Ticks(40);

        host.Pick("torch", "Add an entity under it");
        host.Press(Key.Escape);
        Assert.Equal(["flame", "torch", "torch/entity-3"], host.Rows);

        // What can't be put there stays where it is, and the status bar says why.
        host.Drag("flame", "torch");
        Assert.Equal(["flame", "torch", "torch/entity-3"], host.Rows);
        Assert.Contains(host.Run.ShownText, shown => shown.Text.Contains("which has an entity flame there already", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("crate-4", "zone", "zone/crate-4", "door/handle", "door", "door/handle", "zone", "zone/crate-4")]
    [InlineData("door/handle", null, "handle", "handle", "crate-4", "door", "handle", "zone")]
    public void Dragging_an_entity_onto_another_puts_it_under_that_and_onto_the_empty_part_at_the_top(
        string path, string? onto, string moved, string handle, params string[] rows)
    {
        using var host = HierarchyHost.Start();

        host.Drag(path, onto);

        Assert.Equal(rows, host.Rows);
        Assert.Equal(moved, host.Session.Selected);
        Assert.Contains($"\"opensWith\": \"{handle}\"", host.Text);
    }

    [Theory]
    [InlineData("door", "door/handle")]
    [InlineData("door/handle", "door")]
    [InlineData("door", null)]
    [InlineData("zone", "zone")]
    public void A_drag_to_where_an_entity_is_or_into_itself_does_nothing(string path, string? parent)
    {
        using var host = HierarchyHost.Start(commands: new NotingRunner());

        host.Drag(path, parent);

        Assert.Empty(host.Commands.Lines);
        Assert.Null(host.Session.Selected);
    }

    [Fact]
    public void A_drag_shows_what_is_carried_and_touches_no_file_before_it_ends()
    {
        using var host = HierarchyHost.Start();

        host.Drag("crate-4", "zone", drop: false);

        Assert.Equal(2, host.Run.ShownText.Count(shown => shown.Text == "crate-4"));
        Assert.Equal(HierarchyHost.Yard, host.Text);
    }

    [Fact]
    public void A_list_that_fills_the_panel_still_has_a_place_to_drop_an_entity_at_the_top()
    {
        string crates = string.Join(", ", Enumerable.Range(1, 80).Select(i => $"\"crate-{i}\": {{}}"));
        using var host = HierarchyHost.Start(yard: $$"""{ "entities": { "a": { "children": { "b": {} } }, {{crates}} } }""");
        var panel = host.Run.FrameOf("hierarchy");
        var empty = host.Run.FrameOf(HierarchyPanel.EmptyId);
        Assert.InRange(empty.Height, HierarchyPanel.RowHeight - 0.5f, HierarchyPanel.RowHeight + 0.5f);
        Assert.InRange(empty.Bottom, panel.Bottom - 0.5f, panel.Bottom + 0.5f);

        host.Drag("a/b", onto: null);

        Assert.Equal("b", host.Session.Selected);
    }

    [Fact]
    public void The_menu_on_a_row_does_what_the_keys_do()
    {
        using var host = HierarchyHost.Start();

        host.Pick("zone", "Rename");
        Assert.True(host.Naming);
        host.Enter("area");
        Assert.Equal("area", host.Session.Selected);

        host.Pick("crate-4", "Duplicate");
        Assert.Equal("crate-5", host.Session.Selected);

        host.Pick("door/handle", "Move to the top");
        Assert.Equal("handle", host.Session.Selected);

        host.Pick("door", "Delete");
        Assert.Equal(["area", "crate-4", "crate-5", "handle"], host.Rows);
    }

    /// <summary>A crate off the grid on every axis, a shelf on it with a jar of its own, a sign with no place, and a placed torch.</summary>
    private const string Loose = """
        {
          "entities": {
            "crate": { "transform": { "position": [1.1, -0.3, 2.62], "rotation": [0, 45, 0] }, "model": "models/crate.glb" },
            "shelf": {
              "transform": { "position": [2, 0.5, 0] },
              "children": { "jar": { "transform": { "position": [0.4, 0.13, 0] } } },
            },
            "sign": { "text": "Fragile" },
            "torch": { "scene": "props/torch" },
          },
        }
        """;

    [Fact]
    public void Ctrl_G_puts_the_selected_entity_at_the_nearest_place_of_the_grid_and_undo_takes_it_back()
    {
        using var host = HierarchyHost.Start("crate", yard: Loose);

        host.PressWithControl(Key.G);

        Assert.Equal(Loose.Replace("[1.1, -0.3, 2.62]", "[1, -0.25, 2.5]"), host.Text);
        Assert.Equal("crate", host.Session.Selected);

        host.PressWithControl(Key.Z);
        Assert.Equal(Loose, host.Text);
    }

    [Fact]
    public void Snaps_an_entity_under_another_in_the_numbers_of_its_file_and_leaves_its_parent()
    {
        using var host = HierarchyHost.Start("shelf/jar", yard: Loose);

        host.PressWithControl(Key.G);

        Assert.Equal(Loose.Replace("[0.4, 0.13, 0]", "[0.5, 0.25, 0]"), host.Text);
    }

    [Fact]
    public void Snaps_by_the_step_of_the_settings()
    {
        using var host = HierarchyHost.Start("crate", yard: Loose);
        host.Game.Settings.Change(settings => settings.SnapStep = 2f);

        host.PressWithControl(Key.G);

        Assert.Equal(Loose.Replace("[1.1, -0.3, 2.62]", "[2, 0, 2]"), host.Text);
    }

    [Theory]
    [InlineData("shelf")]
    [InlineData("sign")]
    public void Sends_nothing_for_an_entity_that_is_on_the_grid_already_or_has_no_place(string path)
    {
        using var host = HierarchyHost.Start(path, new NotingRunner(), Loose);

        host.PressWithControl(Key.G);

        Assert.Empty(host.Commands.Lines);
    }

    [Fact]
    public void The_menu_on_a_row_snaps_to_the_grid_and_not_an_entity_with_no_place()
    {
        using var host = HierarchyHost.Start(commands: new NotingRunner(), yard: Loose);

        host.Pick("crate", "Snap to grid");
        Assert.Equal(["scene set yard crate transform.position [1, -0.25, 2.5]"], host.Commands.Lines);

        host.Run.Click(HierarchyPanel.RowId("sign"), MouseButton.Right);
        Assert.True(host.Run.Elements.Single(element => element.Role == UiRole.MenuItem && element.Label == "Snap to grid").Disabled);
    }

    [Fact]
    public void Snaps_an_entity_that_places_a_scene_from_where_that_scene_has_it()
    {
        using var host = HierarchyHost.Start(yard: Loose);
        host.Project.Write("props/torch", """{ "entities": { "torch": { "transform": { "position": [0.2, 1.9, 0] } } } }""");
        host.Run.Ticks(40);
        host.Session.Select("torch");

        host.PressWithControl(Key.G);

        Assert.Equal(new System.Numerics.Vector3(0.25f, 2f, 0f), SuperEditor.Scenes.SceneTransform.Values(host.Session.Scene!.Find("torch")!)!.Value.Position);
    }

    [Fact]
    public void Adds_an_entity_under_another_and_waits_for_its_name()
    {
        using var host = HierarchyHost.Start();
        host.Session.Toggle("door");
        host.Run.Ticks(2);

        host.Pick("door", "Add an entity under it");
        Assert.Equal("door/entity", host.Session.Selected);
        Assert.True(host.Naming);
        Assert.Equal("", host.Run.Element(HierarchyPanel.NameId).Value);

        host.Enter("hinge");
        Assert.Equal(["crate-4", "door", "door/handle", "door/hinge", "zone"], host.Rows);
        Assert.Equal("door/hinge", host.Session.Selected);
    }

    [Fact]
    public void The_Add_menu_adds_an_entity_or_places_a_scene()
    {
        using var host = HierarchyHost.Start();

        host.Click(HierarchyPanel.AddId);
        Assert.Equal(["Entity", "Place props/torch"], host.Run.Elements.Where(element => element.Role == UiRole.MenuItem).Select(item => item.Label));
        host.Run.PickItem("Entity");
        Assert.True(host.Naming);

        // Left without a name, it keeps the one it was added with.
        host.Press(Key.Escape);
        Assert.Equal("entity", host.Session.Selected);

        host.Click(HierarchyPanel.AddId);
        host.Run.PickItem("Place props/torch");
        Assert.Equal("torch", host.Session.Selected);
        Assert.Equal("props/torch", host.Session.Scene!.Find("torch")!.PlacedScene);
        host.Click(HierarchyPanel.AddId);
        host.Run.PickItem("Place props/torch");
        Assert.Equal("torch-2", host.Session.Selected);
    }

    [Fact]
    public void The_Add_menu_works_with_the_keys_alone()
    {
        using var host = HierarchyHost.Start();
        for (int i = 0; i < 30 && !host.Run.Element(HierarchyPanel.AddId).Focused; i++)
        {
            host.Press(Key.Tab);
        }

        host.Press(Key.Enter);
        host.Press(Key.Enter);

        Assert.True(host.Naming);
        host.Enter("lamp");
        Assert.Equal("lamp", host.Session.Selected);
    }

    [Fact]
    public void Adds_the_first_entity_of_an_empty_scene()
    {
        using var host = HierarchyHost.Start(yard: "{}");

        host.Click(HierarchyPanel.AddId);
        host.Run.PickItem("Entity");
        host.Enter("floor");

        Assert.Equal(["floor"], host.Rows);
    }

    [Fact]
    public void F2_leaves_a_list_where_it_is_when_the_row_shows_and_scrolls_to_it_when_it_does_not()
    {
        string crates = string.Join(", ", Enumerable.Range(1, 200).Select(i => $"\"crate-{i}\": {{}}"));
        using var host = HierarchyHost.Start(yard: $$"""{ "entities": { {{crates}} } }""");
        string row = HierarchyPanel.RowId("crate-12");
        host.Click(row);
        var before = host.Run.FrameOf(row);

        host.Press(Key.F2);
        Assert.True(host.Naming);
        Assert.Equal(before.Y, host.Run.FrameOf(row).Y);
        host.Press(Key.Escape);

        host.Run.Input.Scroll(-200f);
        host.Run.Ticks(3);
        Assert.False(host.Has(row));
        host.Press(Key.F2);
        Assert.True(host.Naming);
    }

    [Fact]
    public void A_command_that_is_refused_leaves_the_selection_alone()
    {
        using var host = HierarchyHost.Start("crate-4", NotingRunner.Refusing("No."));

        host.PressWithControl(Key.D);
        host.Drag("crate-4", "zone");
        host.Click(HierarchyPanel.AddId);
        host.Run.PickItem("Entity");

        Assert.Equal("crate-4", host.Session.Selected);
        Assert.False(host.Naming);
    }
}
