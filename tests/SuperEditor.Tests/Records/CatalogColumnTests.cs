using Super;
using SuperEditor.Forms;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Records;

/// <summary>Which columns of the table show, as a person picks them from the menu over it.</summary>
public class CatalogColumnTests
{
    /// <summary>Hides a column or shows it again, with the menu over the table.</summary>
    private static void Toggle(RecordHost host, string title)
    {
        host.Click("catalog-columns");
        host.Run.PickItem(title);
    }

    [Fact]
    public void A_column_is_hidden_and_shown_again()
    {
        using var host = RecordHost.Start("items/axe");

        Toggle(host, "Weight");
        Assert.False(host.Has("sort:weight"));
        Assert.False(host.Has("edit:content/items/axe.json>weight"));
        Assert.True(host.Has("edit:weight"));

        Toggle(host, "Weight");
        Assert.True(host.Has("sort:weight"));
    }

    [Fact]
    public void A_hidden_column_sorts_nothing_until_it_is_back_and_the_filter_still_knows_it()
    {
        using var host = RecordHost.Start("items/axe");
        host.Click("sort:weight");
        Assert.Equal(["bread", "torch", "crypt-key", "new", "axe", "steel-axe"], host.Ids("catalog"));

        Toggle(host, "Weight");
        Assert.Equal(["axe", "bread", "crypt-key", "new", "steel-axe", "torch"], host.Ids("catalog"));

        host.Click("catalog-filter");
        host.Type("weight<1");
        Assert.Equal(["bread", "torch"], host.Ids("catalog"));

        Toggle(host, "Weight");
        host.Click("catalog-filter");
        host.Retype("tool");
        Assert.Equal(["torch", "new", "axe"], host.Ids("catalog"));
    }

    [Fact]
    public void What_is_hidden_is_kept_for_the_next_run_and_so_is_a_column_the_schema_does_not_have()
    {
        using var project = CommandProject.Sample();
        using var folder = new TempFolder();
        string gone = $"{project.Root}|content/.schemas/items.schema.json|column:gone";
        var own = new UserData(folder.Root);
        own.Get<FoldedParts>().Parts.Add(gone);
        using (var run = Editor.Start(project.Open(), userData: own))
        {
            var host = new RecordHost(project, run);
            host.Reveal("items/axe");
            Toggle(host, "Weight");
        }

        own = new UserData(folder.Root);
        using var next = new RecordHost(project, Editor.Start(project.Open(), userData: own));
        next.Reveal("items/axe");
        Assert.False(next.Has("sort:weight"));
        Assert.True(next.Has("sort:name"));

        Toggle(next, "Weight");
        Assert.Equal([gone], own.Get<FoldedParts>().Parts);
    }
}
