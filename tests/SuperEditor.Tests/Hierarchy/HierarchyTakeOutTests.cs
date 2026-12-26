using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Hierarchy;

/// <summary>What the hierarchy shows of the things a scene takes out of the ones it places, and taking them out there.</summary>
public class HierarchyTakeOutTests
{
    private const string Yard = """{ "entities": { "a": {}, "torch": { "scene": "props/torch", "children": { "soot": {} } } } }""";

    private static HierarchyRow Row(HierarchyHost host, string path) => host.Session.Rows.Single(row => row.Path == path);

    [Fact]
    public void A_right_click_on_a_row_inside_a_placed_scene_takes_that_out_and_puts_it_back()
    {
        using var host = HierarchyHost.Start("a", yard: Yard);
        host.Session.Toggle("torch");
        host.Run.Ticks(2);

        host.Pick("torch//flame", "Take out of torch");

        Assert.Equal("""{ "entities": { "a": {}, "torch": { "scene": "props/torch", "flame": null, "children": { "soot": {} } } } }""", host.Text);
        Assert.Equal(["a", "torch", "torch//bracket", "torch//flame", "torch/soot"], host.AllRows);
        Assert.True(Row(host, "torch//flame") is { TakenOut: true, Placed: true, HasChildren: false, Kind: EntityKind.Model, Depth: 1 });
        Assert.False(Row(host, "torch//bracket").TakenOut);
        Assert.True(host.Shows("taken out"));
        Assert.Equal("torch", host.Session.Selected);
        Assert.DoesNotContain(host.Session.Placed, placed => placed.Key == "torch//flame");

        host.Pick("torch//flame", "Put back in torch");
        Assert.Equal(Yard, host.Text);
        Assert.False(Row(host, "torch//flame").TakenOut);

        host.PressWithControl(Key.Z);
        Assert.True(Row(host, "torch//flame").TakenOut);
        host.PressWithControl(Key.Z);
        Assert.Equal(Yard, host.Text);
    }

    [Fact]
    public void An_entity_with_everything_taken_out_can_still_be_opened_and_a_new_one_gets_no_name_of_those()
    {
        using var host = HierarchyHost.Start("torch", yard: """{ "entities": { "torch": { "scene": "one" } } }""");
        host.Project.Write("one", """{ "entities": { "top": { "children": { "entity": {} } } } }""");
        host.Run.Ticks(40);
        host.Game.Commands.Run("scene take-out yard torch entity");
        host.Run.Ticks(2);
        Assert.Equal(["torch"], host.AllRows);

        host.Press(Key.Right);
        Assert.Equal(["torch", "torch//entity"], host.AllRows);
        host.Press(Key.Left);
        Assert.Equal(["torch"], host.AllRows);

        host.Pick("torch", "Add an entity under it");
        Assert.Contains("torch/entity-2", host.AllRows);
    }

    [Fact]
    public void A_click_on_what_is_taken_out_selects_the_entity_it_was_taken_out_of()
    {
        using var host = HierarchyHost.Start("a", yard: """{ "entities": { "a": {}, "torch": { "scene": "props/torch", "flame": null } } }""");
        host.Session.Toggle("torch");
        host.Run.Ticks(2);

        host.Click(HierarchyPanel.RowId("torch//flame"));

        Assert.Equal(["torch"], host.Session.Selection);
    }
}
