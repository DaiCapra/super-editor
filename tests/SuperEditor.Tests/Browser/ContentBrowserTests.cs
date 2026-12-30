using Super;
using SuperEditor.Browser;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Remembering;
using SuperEditor.Tests.Records;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Browser;

public class ContentBrowserTests
{
    /// <summary>The sample with a few files of every kind added, showing its files.</summary>
    private static RecordHost Start(Action<TempProject>? before = null)
    {
        var host = RecordHost.Start(before: project =>
        {
            foreach (string file in new[] { "textures/wall.png", "textures/stone/floor.TGA", "sounds/drip.ogg", "fonts/title.ttf", "models/props/log.glb", "models/axe.glb.cook.json", ".cache/old.png", "notes.txt" })
            {
                project.WriteFile("content/" + file, "12345");
            }

            before?.Invoke(project);
        });
        host.Click(DockHeader.TabId(EditorPanel.Files));
        return host;
    }

    private static ContentBrowser Files(RecordHost host) => host.Game.Files;

    private static string[] Names(RecordHost host) => [.. Files(host).Items.Select(item => item.Name)];

    private static string[] Tree(RecordHost host) => [.. Files(host).Rows.Select(row => row.Path)];

    private static void DoubleClick(RecordHost host, string path)
    {
        host.Click(ContentGridPanel.ItemId(path));
        host.Click(ContentGridPanel.ItemId(path));
        host.Run.Ticks(2);
    }

    [Fact]
    public void The_tab_shows_the_content_folder_in_place_of_the_scene()
    {
        using var host = Start();

        Assert.Equal(["", "fonts", "items", "models", "prefabs", "scenes", "sounds", "textures"], Tree(host));
        Assert.Equal(["fonts", "items", "models", "prefabs", "scenes", "sounds", "textures", "notes.txt"], Names(host));
        Assert.True(host.Has("folders"));
        Assert.True(host.Has("files"));
        Assert.True(host.Has("hierarchy"));
        Assert.False(host.Has("scene-view"));
        Assert.True(host.Has(ContentGridPanel.ItemId("notes.txt")));

        host.Click(DockHeader.TabId(EditorPanel.Records));
        Assert.True(host.Has("records"));
        Assert.False(host.Has("files"));

        host.Click(DockHeader.TabId(EditorPanel.Files));
        Assert.True(host.Has("files"));

        host.Click(DockHeader.TabId(EditorPanel.Scene));
        Assert.True(host.Has("hierarchy"));
        Assert.True(host.Has("scene-view"));
        Assert.False(host.Has("files"));
    }

    [Fact]
    public void Tells_the_kinds_of_file_apart()
    {
        using var host = Start(project => project.WriteFile("content/loose.json", "{}"));

        void Is(string path, FileKind kind)
        {
            Files(host).Enter(ContentFolder.Above(path));
            Assert.Equal(kind, Assert.Single(Files(host).Items, item => item.Path == path).Kind);
        }

        Is("models/axe.glb", FileKind.Model);
        Is("models/axe.glb.cook.json", FileKind.Other);
        Is("textures/wall.png", FileKind.Texture);
        Is("textures/stone/floor.TGA", FileKind.Texture);
        Is("sounds/drip.ogg", FileKind.Sound);
        Is("fonts/title.ttf", FileKind.Font);
        Is("scenes/crypt.scene", FileKind.Scene);
        Is("prefabs/props/torch.prefab", FileKind.Prefab);
        Is("items/axe.json", FileKind.Record);
        Is("loose.json", FileKind.Other);
        Is("notes.txt", FileKind.Other);
        Is("models/props", FileKind.Folder);
    }

    [Fact]
    public void A_click_in_the_tree_opens_a_folder_and_the_arrow_shows_the_ones_in_it()
    {
        using var host = Start();

        host.Click(FolderTreePanel.RowId("textures"));
        Assert.Equal(["stone", "wall.png"], Names(host));
        Assert.DoesNotContain("textures/stone", Tree(host));

        host.Click(FolderTreePanel.ArrowId("textures"));
        host.Click(FolderTreePanel.RowId("textures/stone"));
        Assert.Equal(["floor.TGA"], Names(host));

        host.Click(FolderTreePanel.ArrowId("textures"));
        Assert.DoesNotContain("textures/stone", Tree(host));
        Assert.Equal("textures/stone", Files(host).Folder);
    }

    [Fact]
    public void A_double_click_opens_a_folder_and_the_path_leads_back()
    {
        using var host = Start();
        host.Click(ContentGridPanel.ItemId("textures"));
        Assert.Equal("textures", Files(host).Selected);
        Assert.Equal("", Files(host).Folder);

        host.Run.Ticks(200);
        DoubleClick(host, "textures");
        DoubleClick(host, "textures/stone");
        Assert.Equal("textures/stone", Files(host).Folder);
        Assert.Contains("textures/stone", Tree(host));

        host.Click(ContentGridPanel.PathId("textures"));
        Assert.Equal("textures", Files(host).Folder);
        host.Click(ContentGridPanel.PathId(""));
        Assert.Equal("", Files(host).Folder);
    }

    [Fact]
    public void Two_slow_clicks_or_two_on_different_files_open_nothing()
    {
        using var host = Start();

        host.Click(ContentGridPanel.ItemId("textures"));
        host.Run.Ticks(200);
        host.Click(ContentGridPanel.ItemId("textures"));
        host.Click(ContentGridPanel.ItemId("models"));

        Assert.Equal("", Files(host).Folder);
        Assert.Equal("models", Files(host).Selected);
    }

    [Fact]
    public void A_record_opens_in_its_form_and_a_scene_in_the_scene_view()
    {
        using var host = Start();
        Files(host).Enter("items");
        host.Run.Ticks(2);

        DoubleClick(host, "items/bread.json");
        Assert.Equal("content/items/bread.json", host.Records.Selected);
        Assert.True(host.Has("record-id"));
        Assert.False(host.Has("files"));

        host.Click(DockHeader.TabId(EditorPanel.Files));
        Assert.Equal("items", Files(host).Folder);
        Files(host).Enter("prefabs/props");
        host.Run.Ticks(2);
        host.Click(ContentGridPanel.ItemId("prefabs/props/torch.prefab"));
        host.Click(FilePanel.OpenId);
        host.Run.Ticks(2);
        Assert.Equal("props/torch.prefab", host.Session.Name);
        Assert.True(host.Has("scene-view"));
        Assert.False(host.Has("files"));
    }

    [Fact]
    public void Opening_the_scene_that_is_open_keeps_what_is_selected_in_it()
    {
        using var host = Start();
        host.Session.Select("door");
        Files(host).Enter("scenes");
        host.Run.Ticks(2);

        DoubleClick(host, "scenes/crypt.scene");

        Assert.True(host.Has("scene-view"));
        Assert.Equal("door", host.Session.Selected);
    }

    [Fact]
    public void A_filter_finds_the_files_in_the_folders_under_the_open_one_too()
    {
        using var host = Start();

        host.Click(ContentGridPanel.FilterId(FileKind.Texture));
        Assert.Equal(["floor.TGA", "wall.png"], Names(host));
        Assert.True(host.Run.Element(ContentGridPanel.FilterId(FileKind.Texture)).Checked);

        host.Click(ContentGridPanel.FilterId(FileKind.Font));
        Assert.Equal(["floor.TGA", "title.ttf", "wall.png"], Names(host));

        host.Click(FolderTreePanel.RowId("textures"));
        Assert.Equal(["floor.TGA", "wall.png"], Names(host));

        host.Click(FolderTreePanel.RowId("sounds"));
        Assert.True(host.Shows("No matches."));

        host.Click(ContentGridPanel.FilterId(FileKind.Texture));
        host.Click(ContentGridPanel.FilterId(FileKind.Font));
        Assert.Equal(["drip.ogg"], Names(host));
    }

    [Fact]
    public void The_slider_makes_the_tiles_bigger_and_a_list_at_its_end()
    {
        using var host = Start();
        float Wide() => host.Run.FrameOf(ContentGridPanel.ItemId("fonts")).Width;
        float before = Wide();
        var slider = host.Run.FrameOf(ContentGridPanel.SizeId);

        host.ClickAt(new(slider.X + slider.Width - 2f, slider.Middle.Y));
        host.Run.Ticks(3);
        Assert.Equal(1f, Files(host).Size);
        Assert.True(Wide() > before);

        host.ClickAt(new(slider.X + 2f, slider.Middle.Y));
        host.Run.Ticks(3);
        Assert.True(Files(host).IsList);
        Assert.Equal(HierarchyPanel.RowHeight, host.Run.FrameOf(ContentGridPanel.ItemId("fonts")).Height);
        Assert.Equal(host.Run.FrameOf(ContentGridPanel.ItemId("fonts")).X, host.Run.FrameOf(ContentGridPanel.ItemId("items")).X);
    }

    [Fact]
    public void The_size_is_kept_for_the_next_run()
    {
        using var folder = new TempFolder();
        using var project = Tests.Commands.CommandProject.Sample();
        for (int run = 0; run < 2; run++)
        {
            using var editor = Editor.Start(project.Open(), userData: new UserData(folder.Root));
            Assert.Equal(run == 0 ? new KeptBrowser().Size : 0.8f, editor.Game.Files.Size);
            editor.Game.Files.Size = 0.8f;
        }
    }

    [Fact]
    public void The_arrows_go_through_the_tiles_and_enter_and_backspace_through_the_folders()
    {
        using var host = Start(project =>
        {
            for (int i = 0; i < 20; i++)
            {
                project.WriteFile($"content/many/{i}.txt", "");
            }
        });
        Files(host).Enter("many");
        host.Run.Ticks(2);
        int columns = Files(host).Columns;
        Assert.InRange(columns, 3, 9);

        host.Press(Key.Right);
        Assert.Equal("many/0.txt", Files(host).Selected);
        host.Press(Key.Right);
        host.Press(Key.Down);
        Assert.Equal($"many/{columns + 1}.txt", Files(host).Selected);
        host.Press(Key.Left);
        host.Press(Key.Up);
        Assert.Equal("many/0.txt", Files(host).Selected);
        host.Press(Key.Up);
        host.Press(Key.Left);
        Assert.Equal("many/0.txt", Files(host).Selected);
        for (int i = 0; i < 20; i++)
        {
            host.Press(Key.Down);
        }

        Assert.Equal(19 / columns, Files(host).Items.ToList().FindIndex(item => item.Path == Files(host).Selected) / columns);
        Assert.True(host.Has(ContentGridPanel.ItemId(Files(host).Selected!)));

        host.Press(Key.Escape);
        Assert.Null(Files(host).Selected);
        host.Press(Key.Backspace);
        Assert.Equal("", Files(host).Folder);
        Assert.Equal("many", Files(host).Selected);
        host.Press(Key.Enter);
        Assert.Equal("many", Files(host).Folder);
    }

    [Fact]
    public void A_step_down_into_a_shorter_last_row_goes_to_its_end()
    {
        using var host = Start(project =>
        {
            for (int i = 0; i < 31; i++)
            {
                project.WriteFile($"content/many/{i}.txt", "");
            }
        });
        var files = Files(host);
        files.Enter("many");
        int columns = files.Columns;
        int full = 31 / columns * columns;
        Assert.InRange(31 % columns, 1, columns - 1);
        files.Select($"many/{full - 1}.txt");

        files.Step(columns);

        Assert.Equal("many/30.txt", files.Selected);
        files.Step(columns);
        Assert.Equal("many/30.txt", files.Selected);
    }

    [Fact]
    public void The_arrows_are_the_files_again_once_one_is_clicked_after_the_slider()
    {
        using var host = Start();
        var slider = host.Run.FrameOf(ContentGridPanel.SizeId);
        host.ClickAt(slider.Middle);
        host.Run.Ticks(3);
        float size = Files(host).Size;

        host.Click(ContentGridPanel.ItemId("fonts"));
        host.Press(Key.Right);

        Assert.Equal("items", Files(host).Selected);
        Assert.Equal(size, Files(host).Size);
    }

    [Fact]
    public void Says_what_there_is_to_know_about_a_file()
    {
        using var host = Start();
        Files(host).Enter("textures");
        host.Run.Ticks(2);

        host.Click(ContentGridPanel.ItemId("textures/wall.png"));

        foreach (string text in new[] { "content/textures/wall.png", "Texture", "5 bytes" })
        {
            Assert.True(host.Shows(text), text);
        }

        Assert.True(host.Has(FilePanel.OpenId));
        Assert.Equal("content/textures/wall.png", host.Run.ShownText.Last(shown => shown.Text.StartsWith("content/")).Text);
    }

    [Theory]
    [InlineData(1, "1 byte")]
    [InlineData(1023, "1023 bytes")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    public void Says_a_size_to_read_at_a_glance(int bytes, string text)
    {
        using var host = Start(project => project.WriteFile("content/sized.txt", new string('a', bytes)));

        host.Click(ContentGridPanel.ItemId("sized.txt"));

        Assert.Contains(host.Run.ShownText, shown => shown.Text == text);
    }

    [Fact]
    public void Follows_files_and_folders_that_come_and_go()
    {
        using var host = Start();
        Files(host).Enter("textures/stone");
        Files(host).Select("textures/stone/floor.TGA");

        host.Project.WriteFile("content/textures/stone/roof.png", "");
        host.Run.Ticks(130);
        Assert.Equal(["floor.TGA", "roof.png"], Names(host));
        Assert.Equal("textures/stone/floor.TGA", Files(host).Selected);

        Directory.Delete(Path.Combine(host.Project.Root, "content", "textures", "stone"), recursive: true);
        host.Run.Ticks(130);
        Assert.Equal("textures", Files(host).Folder);
        Assert.Equal(["wall.png"], Names(host));
        Assert.Null(Files(host).Selected);
    }

    [Fact]
    public void Looks_at_no_folder_while_it_does_not_show()
    {
        using var host = Start();
        host.Click(DockHeader.TabId(EditorPanel.Scene));
        var items = Files(host).Items;

        host.Project.WriteFile("content/new.png", "");
        host.Run.Ticks(130);
        Assert.Same(items, Files(host).Items);

        host.Click(DockHeader.TabId(EditorPanel.Files));
        Assert.Contains("new.png", Names(host));
    }

    [Fact]
    public void Stays_when_something_is_picked_in_the_scene_and_makes_way_for_a_record_that_shares_its_place()
    {
        using var host = Start();
        host.Session.Select("door", reveal: true);
        host.Run.Ticks(3);
        Assert.True(host.Has("files"));
        Assert.True(host.Has("entity-name"));

        host.Reveal("items/axe");
        Assert.True(host.Has("records"));
        Assert.False(Files(host).Showing);
    }

    [Fact]
    public void The_keys_leave_the_scene_and_the_records_alone()
    {
        using var host = RecordHost.Start(commands: new NotingRunner());
        host.Session.Select("door");
        host.Click(DockHeader.TabId(EditorPanel.Files));

        host.Press(Key.Delete);
        host.Press(Key.F2);
        host.Press(Key.Down);

        Assert.Empty(host.Commands.Lines);
        Assert.Equal("door", host.Session.Selected);
        Assert.True(host.Has("files"));
    }

    [Fact]
    public void Says_so_when_there_is_no_content_or_no_project()
    {
        using var empty = new TempProject();
        Directory.Delete(Path.Combine(empty.Root, "content"), recursive: true);
        using (var run = Editor.Start(empty.Open()))
        {
            run.Click(DockHeader.TabId(EditorPanel.Files));
            Assert.True(run.Shows("No content folder."));
        }

        using (var run = Editor.Start())
        {
            run.Click(DockHeader.TabId(EditorPanel.Files));
            Assert.True(run.Shows("No project open."));
        }
    }

    [Fact]
    public void An_empty_folder_says_so()
    {
        using var host = Start(project => Directory.CreateDirectory(Path.Combine(project.Root, "content", "empty")));

        host.Click(FolderTreePanel.RowId("empty"));

        Assert.True(host.Shows("Empty folder."));
    }
}
