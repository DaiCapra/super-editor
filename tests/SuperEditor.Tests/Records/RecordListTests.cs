using Super;
using Super.Ui;
using SuperEditor.Records;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Records;

public class RecordListTests
{
    private static string Row(string item) => RecordListPanel.RowId($"content/items/{item}.json");

    private static string[] Listed(RecordHost host) =>
        [.. host.Run.Elements.Where(element => element.Role == UiRole.Option && element.Frame.X < host.Run.FrameOf("records").X + 100f).OrderBy(element => element.Frame.Y).Select(element => element.Label)];

    [Fact]
    public void The_tabs_choose_between_the_hierarchy_and_the_records()
    {
        using var host = RecordHost.Start();
        Assert.True(host.Has("hierarchy"));
        Assert.False(host.Has("records"));
        var left = host.Run.FrameOf("hierarchy");

        host.Click(SideTabs.RecordsId);

        Assert.False(host.Has("hierarchy"));
        Assert.Equal(left, host.Run.FrameOf("records"));
        Assert.Equal(["axe", "bread", "crypt-key", "steel-axe", "torch"], Listed(host));
        Assert.True(host.Has("record-note"));

        host.Click(SideTabs.HierarchyId);
        Assert.True(host.Has("hierarchy"));
        Assert.False(host.Has("records"));
    }

    [Fact]
    public void A_click_shows_a_record_and_the_status_bar_names_it()
    {
        using var host = RecordHost.Start();
        host.Click(SideTabs.RecordsId);

        host.Click(Row("bread"));

        Assert.True(host.Has("record-id"));
        Assert.Equal("content/items/bread.json", host.Run.Game.Records.Selected);
        Assert.Contains(host.Run.ShownText, shown => shown.Text == "items/bread");
    }

    [Fact]
    public void A_click_on_a_catalog_hides_its_records_and_another_shows_them()
    {
        using var host = RecordHost.Start("items/axe");

        host.Click(RecordListPanel.CatalogId("items"));
        Assert.Empty(Listed(host));

        host.Click(RecordListPanel.CatalogId("items"));
        Assert.Equal(5, Listed(host).Length);
    }

    [Fact]
    public void The_arrows_move_through_the_records_and_escape_selects_none()
    {
        using var host = RecordHost.Start("items/axe");

        host.Press(Key.Down);
        Assert.Equal("content/items/bread.json", host.Run.Game.Records.Selected);
        host.Press(Key.Up);
        host.Press(Key.Up);
        Assert.Equal("content/items/axe.json", host.Run.Game.Records.Selected);
        host.Press(Key.Escape);
        Assert.Null(host.Run.Game.Records.Selected);
    }

    [Fact]
    public void Delete_leaves_the_scenes_selected_entity_alone_while_the_records_show()
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start(commands: commands);
        host.Session.Select(host.Session.Rows[0].Path);
        string? selected = host.Session.Selected;
        host.Click(SideTabs.RecordsId);

        host.Press(Key.Delete);
        host.Press(Key.Down);

        Assert.Empty(commands.Lines);
        Assert.Equal(selected, host.Session.Selected);
    }

    [Fact]
    public void Picking_something_in_the_scene_goes_back_to_the_hierarchy()
    {
        using var host = RecordHost.Start("items/axe");

        host.Session.Select(host.Session.Rows[0].Path, reveal: true);
        host.Run.Ticks(3);

        Assert.True(host.Has("hierarchy"));
        Assert.True(host.Has("entity-name"));
    }

    [Fact]
    public void Follows_records_that_come_and_go()
    {
        using var host = RecordHost.Start("items/axe");

        TempFolder.Write(host.FileOf("pie"), """{ "id": "pie-10" }""");
        TempFolder.Write(host.FileOf("tart"), """{ "id": "pie-9" }""");
        File.Delete(host.FileOf("axe"));
        host.Run.Ticks(130);

        Assert.Equal(["bread", "crypt-key", "pie-9", "pie-10", "steel-axe", "torch"], Listed(host));
        Assert.Null(host.Run.Game.Records.Selected);
    }

    [Fact]
    public void Lists_a_file_that_cannot_be_read_and_says_what_is_wrong_with_it()
    {
        using var host = RecordHost.Start("items/axe", before: project =>
            File.WriteAllText(Path.Combine(project.Root, "content", "items", "bad.json"), "{\n  \"id\": oops\n}"));

        host.Click(Row("bad"));

        Assert.Contains("bad.json", Listed(host));
        Assert.StartsWith("content/items/bad.json can't be read. Line 2:", host.Run.Game.Records.Open!.Problem);
        Assert.True(host.Has("record-problem"));

        host.Rewrite("bad", "oops", "\"good\"");
        Assert.Contains("good", Listed(host));
        Assert.False(host.Has("record-problem"));
    }

    [Fact]
    public void Says_how_a_project_gets_its_first_catalog()
    {
        using var project = new TempProject();
        using var run = Editor.Start(project.Open());

        RunHelp.Click(run, SideTabs.RecordsId);

        Assert.True(RunHelp.Has(run, "records-note"));
        Assert.Contains(run.ShownText, shown => shown.Text.StartsWith("This project has no catalogs yet."));
    }

    [Fact]
    public void Works_with_no_project_open()
    {
        using var run = Editor.Start();

        RunHelp.Click(run, SideTabs.RecordsId);

        Assert.Contains(run.ShownText, shown => shown.Text == "No project is open.");
    }
}
