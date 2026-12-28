using Super;
using SuperEditor.Records;
using SuperEditor.SceneView;
using SuperEditor.Tests.Commands;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Records;

public class RecordListTests
{
    private static string Row(string item) => RecordListPanel.RowId($"content/items/{item}.json");

    private static string[] Listed(RecordHost host) => host.Ids("records");

    [Fact]
    public void A_record_that_is_put_in_another_folder_stays_selected()
    {
        using var host = RecordHost.Start("items/axe");

        Assert.True(host.Game.Commands.Run("move items/axe items/tools").Ok);
        host.Run.Ticks(3);
        Assert.Equal("content/items/tools/axe.json", host.Records.Selected);
        Assert.Equal("items/axe", host.Records.Open?.Record.Name);

        host.Undo();
        host.Run.Ticks(3);
        Assert.Equal("content/items/axe.json", host.Records.Selected);
    }

    [Fact]
    public void The_tabs_choose_between_the_scene_and_the_records()
    {
        using var host = RecordHost.Start();
        Assert.True(host.Has("scene-view"));
        Assert.False(host.Has("records"));
        Assert.False(host.Has("catalog"));
        var middle = host.Run.FrameOf("scene-view");
        float top = host.Run.FrameOf(SceneTabs.StripId).Y;

        host.Click(DockHeader.TabId(EditorPanel.Records));

        Assert.True(host.Has("hierarchy"));
        Assert.False(host.Has("scene-view"));
        var (list, table) = (host.Run.FrameOf("records"), host.Run.FrameOf("catalog"));
        Assert.Equal((middle.X, top, middle.Bottom), (list.X, list.Y, list.Bottom));
        Assert.Equal((list.Right + EditorLayout.Line, middle.Right), (table.X, table.Right));
        Assert.Equal(["axe", "bread", "crypt-key", "steel-axe", "torch"], Listed(host));
        Assert.Equal(Listed(host), host.Ids("catalog"));
        Assert.True(host.Has("sort:weight"));
        Assert.True(host.Has("sort:healing.amount"));
        Assert.True(host.Has("properties-note"), "Nothing among the records was selected yet.");

        host.Click(DockHeader.TabId(EditorPanel.Scene));
        Assert.True(host.Has("hierarchy"));
        Assert.True(host.Has("scene-view"));
        Assert.False(host.Has("records"));
    }

    [Fact]
    public void A_click_shows_a_record_and_the_status_bar_names_it()
    {
        using var host = RecordHost.Start();
        host.Click(DockHeader.TabId(EditorPanel.Records));

        host.Click(Row("bread"));

        Assert.True(host.Has("record-id"));
        Assert.Equal("content/items/bread.json", host.Records.Selected);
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
        Assert.Equal("content/items/bread.json", host.Records.Selected);
        host.Press(Key.Up);
        host.Press(Key.Up);
        Assert.Equal("content/items/axe.json", host.Records.Selected);
        host.Press(Key.Escape);
        Assert.Null(host.Records.Selected);
    }

    [Fact]
    public void Delete_leaves_the_scenes_selected_entity_alone_while_the_records_show()
    {
        using var host = RecordHost.Start(commands: new NotingRunner());
        host.Session.Select(host.Session.Rows[0].Path);
        string? selected = host.Session.Selected;
        host.Click(DockHeader.TabId(EditorPanel.Records));

        host.Press(Key.Delete);
        host.Press(Key.Down);

        Assert.Empty(host.Commands.Lines);
        Assert.Equal(selected, host.Session.Selected);
    }

    [Fact]
    public void Picking_something_in_the_scene_brings_its_properties_back()
    {
        using var host = RecordHost.Start();
        host.Reveal("items/axe");
        Assert.False(host.Has("entity-name"));

        host.Session.Select(host.Session.Rows[0].Path, reveal: true);
        host.Run.Ticks(3);

        Assert.True(host.Has("hierarchy"));
        Assert.True(host.Has("entity-name"));
    }

    [Fact]
    public void Follows_records_that_come_and_go()
    {
        using var host = RecordHost.Start("items/axe");

        host.Project.WriteFile("content/items/pie.json", """{ "id": "pie-10" }""");
        host.Project.WriteFile("content/items/tart.json", """{ "id": "pie-9" }""");
        File.Delete(host.FileOf("axe"));
        host.Run.Ticks(130);

        Assert.Equal(["bread", "crypt-key", "pie-9", "pie-10", "steel-axe", "torch"], Listed(host));
        Assert.Null(host.Records.Selected);
    }

    [Fact]
    public void Lists_a_file_that_cannot_be_read_and_says_what_is_wrong_with_it()
    {
        using var host = RecordHost.Start("items/axe", before: project =>
            project.WriteFile("content/items/bad.json", "{\n  \"id\": oops\n}"));

        host.Click(Row("bad"));

        Assert.Contains("bad.json", Listed(host));
        Assert.StartsWith("content/items/bad.json can't be read. Line 2:", host.Records.Open!.Problem);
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

        run.Click(DockHeader.TabId(EditorPanel.Records));

        Assert.True(run.Has("records-note"));
        Assert.Contains(run.ShownText, shown => shown.Text.StartsWith("This project has no catalogs yet."));
    }

    [Fact]
    public void Works_with_no_project_open()
    {
        using var run = Editor.Start();

        run.Click(DockHeader.TabId(EditorPanel.Records));

        Assert.Contains(run.ShownText, shown => shown.Text == "No project is open.");
    }
}
