using Super;
using Super.Ui;
using SuperEditor.Commands;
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

        host.Type("archway");
        Assert.Contains("\"door\"", host.Text);
        host.Press(Key.Enter);

        Assert.False(host.Naming);
        Assert.Equal(["archway", "archway/handle", "crate-4", "zone"], host.Rows);
        Assert.Equal("archway", host.Session.Selected);
        Assert.Contains("\"opens-with\": \"archway/handle\"", host.Text);

        // The field has let go of the keyboard, so Ctrl+Z is the scene's again.
        host.PressWithControl(Key.Z);
        Assert.Equal(HierarchyHost.Yard, host.Text);
        Assert.Equal("door", host.Session.Selected);
    }

    [Fact]
    public void Escape_gives_up_a_name_and_does_nothing_else()
    {
        var commands = new NotingRunner();
        using var host = HierarchyHost.Start("door", commands);

        host.Press(Key.F2);
        host.Type("gate");
        host.Press(Key.Escape);

        Assert.False(RunHelp.Has(host.Run, HierarchyPanel.NameId));
        Assert.Empty(commands.Lines);
        Assert.Equal("door", host.Session.Selected);
        host.Press(Key.Escape);
        Assert.Null(host.Session.Selected);
    }

    [Fact]
    public void Takes_the_name_when_the_field_is_left()
    {
        using var host = HierarchyHost.Start("door");
        host.Press(Key.F2);
        host.Type("gate");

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
        host.Type("zone");
        host.Press(Key.Enter);

        Assert.True(host.Naming);
        Assert.Equal("zone", host.Run.Element(HierarchyPanel.NameId).Value);
        Assert.Contains(host.Run.ShownText, shown => shown.Text.Contains("already", StringComparison.Ordinal));
        Assert.Equal(HierarchyHost.Yard, host.Text);

        host.Type("gate");
        host.Press(Key.Enter);
        Assert.Contains("gate", host.Rows);
    }

    [Fact]
    public void Enter_on_the_same_name_or_none_runs_nothing()
    {
        var commands = new NotingRunner();
        using var host = HierarchyHost.Start("door", commands);

        host.Press(Key.F2);
        host.Press(Key.Enter);
        Assert.False(host.Naming);
        host.Press(Key.F2);
        host.Type(" ");
        host.Press(Key.Enter);

        Assert.False(host.Naming);
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void Writes_names_with_spaces_so_the_command_reads_them_as_one()
    {
        using var host = HierarchyHost.Start("door/handle");

        host.Press(Key.F2);
        host.Type("big handle");
        host.Press(Key.Enter);

        Assert.Equal("door/big handle", host.Session.Selected);
        host.PressWithControl(Key.D);
        Assert.Equal("door/big handle-2", host.Session.Selected);
    }

    [Fact]
    public void F2_in_a_property_takes_what_was_typed_there_and_then_the_name_has_the_keyboard()
    {
        using var host = HierarchyHost.Start("door");
        host.Click("edit:transform.position.x");
        host.Type("3");

        host.Press(Key.F2);
        Assert.True(host.Naming);
        host.Type("gate");
        host.Press(Key.Enter);

        Assert.Equal("gate", host.Session.Selected);
        Assert.Contains("\"position\": [3, 0, 0]", host.Text);
        Assert.Equal("3", host.Run.Element("edit:transform.position.x").Value);
    }

    [Fact]
    public void Stops_typing_a_name_when_the_entity_is_gone()
    {
        using var host = HierarchyHost.Start("zone");
        host.Press(Key.F2);
        host.Type("area");

        host.Project.Write("yard", """{ "entities": { "door": {} } }""");
        host.Run.Ticks(20);

        Assert.Null(host.Session.Selected);
        Assert.False(RunHelp.Has(host.Run, HierarchyPanel.NameId));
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
    public void Dragging_an_entity_onto_another_puts_it_under_that()
    {
        using var host = HierarchyHost.Start();

        host.Drag("crate-4", HierarchyPanel.RowId("zone"));

        Assert.Equal(["door", "door/handle", "zone", "zone/crate-4"], host.Rows);
        Assert.Equal("zone/crate-4", host.Session.Selected);
    }

    [Fact]
    public void Dragging_an_entity_onto_the_empty_part_puts_it_at_the_top()
    {
        using var host = HierarchyHost.Start();

        host.Drag("door/handle", HierarchyPanel.EmptyId);

        Assert.Equal(["crate-4", "door", "handle", "zone"], host.Rows);
        Assert.Equal("handle", host.Session.Selected);
        Assert.Contains("\"opens-with\": \"handle\"", host.Text);
    }

    [Theory]
    [InlineData("door", "door/handle")]
    [InlineData("door/handle", "door")]
    [InlineData("door", null)]
    [InlineData("zone", "zone")]
    public void A_drag_to_where_an_entity_is_or_into_itself_does_nothing(string path, string? parent)
    {
        var commands = new NotingRunner();
        using var host = HierarchyHost.Start(commands: commands);

        host.Drag(path, parent is null ? HierarchyPanel.EmptyId : HierarchyPanel.RowId(parent));

        Assert.Empty(commands.Lines);
        Assert.Null(host.Session.Selected);
    }

    [Fact]
    public void A_drag_shows_what_is_carried_and_touches_no_file_before_it_ends()
    {
        using var host = HierarchyHost.Start();

        host.Drag("crate-4", HierarchyPanel.RowId("zone"), drop: false);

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

        host.Drag("a/b", HierarchyPanel.EmptyId);

        Assert.Equal("b", host.Session.Selected);
    }

    [Fact]
    public void The_menu_on_a_row_does_what_the_keys_do()
    {
        using var host = HierarchyHost.Start();

        host.Pick("zone", "Rename");
        Assert.True(host.Naming);
        host.Type("area");
        host.Press(Key.Enter);
        Assert.Equal("area", host.Session.Selected);

        host.Pick("crate-4", "Duplicate");
        Assert.Equal("crate-5", host.Session.Selected);

        host.Pick("door/handle", "Move to the top");
        Assert.Equal("handle", host.Session.Selected);

        host.Pick("door", "Delete");
        Assert.Equal(["area", "crate-4", "crate-5", "handle"], host.Rows);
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

        host.Run.Input.Type("hinge");
        host.Run.Ticks(2);
        host.Press(Key.Enter);
        Assert.Equal(["crate-4", "door", "door/handle", "door/hinge", "zone"], host.Rows);
        Assert.Equal("door/hinge", host.Session.Selected);
    }

    [Fact]
    public void The_Add_menu_adds_an_entity_or_places_a_scene()
    {
        using var host = HierarchyHost.Start();

        host.Click(HierarchyPanel.AddId);
        Assert.Equal(["Entity", "Place props/torch"], host.Run.Elements.Where(element => element.Role == UiRole.MenuItem).Select(item => item.Label));
        host.PickItem("Entity");
        Assert.True(host.Naming);

        // Left without a name, it keeps the one it was added with.
        host.Press(Key.Escape);
        Assert.Equal("entity", host.Session.Selected);

        host.Click(HierarchyPanel.AddId);
        host.PickItem("Place props/torch");
        Assert.Equal("torch", host.Session.Selected);
        Assert.Equal("props/torch", host.Session.Scene!.Find("torch")!.PlacedScene);
        host.Click(HierarchyPanel.AddId);
        host.PickItem("Place props/torch");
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
        host.Run.Input.Type("lamp");
        host.Run.Ticks(2);
        host.Press(Key.Enter);
        Assert.Equal("lamp", host.Session.Selected);
    }

    [Fact]
    public void Adds_the_first_entity_of_an_empty_scene()
    {
        using var host = HierarchyHost.Start(yard: "{}");

        host.Click(HierarchyPanel.AddId);
        host.PickItem("Entity");
        host.Run.Input.Type("floor");
        host.Run.Ticks(2);
        host.Press(Key.Enter);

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
        Assert.False(RunHelp.Has(host.Run, row));
        host.Press(Key.F2);
        Assert.True(host.Naming);
    }

    [Fact]
    public void A_command_that_is_refused_leaves_the_selection_alone()
    {
        using var host = HierarchyHost.Start("crate-4", NotingRunner.Refusing("No."));

        host.PressWithControl(Key.D);
        host.Drag("crate-4", HierarchyPanel.RowId("zone"));
        host.Click(HierarchyPanel.AddId);
        host.PickItem("Entity");

        Assert.Equal("crate-4", host.Session.Selected);
        Assert.False(host.Naming);
    }
}
