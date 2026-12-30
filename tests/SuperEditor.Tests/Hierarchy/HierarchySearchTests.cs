using Super;
using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Hierarchy;

/// <summary>The search field over the hierarchy's rows.</summary>
public class HierarchySearchTests
{
    private static void Search(HierarchyHost host, string text)
    {
        host.Click(HierarchyPanel.SearchId);
        host.Retype(text);
    }

    [Fact]
    public void Shows_what_matches_in_any_case_with_what_it_is_under()
    {
        using var host = HierarchyHost.Start();
        host.Session.Toggle("door");
        host.Run.Ticks(2);

        Search(host, "HAND");

        Assert.Equal(["door", "door/handle"], host.Rows);
        Assert.True(host.Has(HierarchyPanel.RowId("door/handle")));
        Assert.False(host.Has(HierarchyPanel.RowId("zone")));
    }

    [Fact]
    public void Says_when_nothing_matches_and_shows_all_again_when_emptied()
    {
        using var host = HierarchyHost.Start();
        Search(host, "nothing");

        Assert.Empty(host.Rows);
        Assert.True(host.Shows("No matches."));

        host.Click(HierarchyPanel.ClearId);
        Assert.Equal(["crate-4", "door", "door/handle", "zone"], host.Rows);
    }

    [Fact]
    public void Emptying_the_search_opens_the_way_to_what_was_selected()
    {
        using var host = HierarchyHost.Start();
        host.Session.Toggle("door");
        host.Run.Ticks(2);
        Search(host, "handle");
        host.Click(HierarchyPanel.RowId("door/handle"));

        host.Click(HierarchyPanel.ClearId);

        Assert.True(host.Has(HierarchyPanel.RowId("door/handle")));
        Assert.Equal("door/handle", host.Session.Selected);
    }

    [Fact]
    public void Select_all_takes_the_matches_and_not_what_they_are_under()
    {
        using var host = HierarchyHost.Start();
        Search(host, "handle");
        host.Click(HierarchyPanel.RowId("door/handle"));

        host.PressWithControl(Key.A);

        Assert.Equal(["door/handle"], host.Session.Selection);
    }

    [Fact]
    public void The_delete_key_is_the_fields_while_it_is_typed_in()
    {
        using var host = HierarchyHost.Start("zone", new NotingRunner());
        Search(host, "zo");

        host.Press(Key.Delete);

        Assert.Empty(host.Commands.Lines);
    }

    [Fact]
    public void Adding_an_entity_empties_the_search_so_its_name_can_be_typed()
    {
        using var host = HierarchyHost.Start();
        Search(host, "handle");

        host.Run.Click(HierarchyPanel.EmptyId, MouseButton.Right);
        host.Run.PickItem("Add entity");
        host.Run.Ticks(2);

        Assert.Equal("", host.Session.Filter);
        Assert.True(host.Naming);
    }
}
