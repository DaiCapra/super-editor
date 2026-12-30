using Rendition;
using Super;
using SuperEditor.Browser;
using SuperEditor.Commands;
using SuperEditor.Docking;
using SuperEditor.Play;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Records;
using SuperEditor.Tests.SceneView;

namespace SuperEditor.Tests.Browser;

/// <summary>What a person does with the files of scenes and prefabs in the content browser.</summary>
public class PrefabFilesTests
{
    private static RecordHost Start(string folder)
    {
        var host = RecordHost.Start();
        return Show(host, folder);
    }

    private static RecordHost Show(RecordHost host, string folder)
    {
        host.Click(DockHeader.TabId(EditorPanel.Files));
        host.Game.Files.Enter(folder);
        host.Run.Ticks(2);
        return host;
    }

    private static void New(RecordHost host, string item)
    {
        host.Click(ContentGridPanel.NewId);
        host.Run.PickItem(item);
    }

    [Fact]
    public void A_new_prefab_goes_in_the_open_folder_and_gets_the_name_that_is_typed()
    {
        using var host = Start("prefabs/props");

        New(host, "New prefab");
        Assert.True(File.Exists(host.Project.FileOf("props/prefab.prefab")));
        Assert.True(host.Run.Element(ContentGridPanel.NameId).Focused);
        host.Type("candle");
        host.Press(Key.Enter);

        Assert.True(File.Exists(host.Project.FileOf("props/candle.prefab")));
        Assert.False(File.Exists(host.Project.FileOf("props/prefab.prefab")));
        Assert.Equal("prefabs/props/candle.prefab", host.Game.Files.Selected);
        Assert.False(host.Has(ContentGridPanel.NameId));
    }

    [Fact]
    public void A_new_scene_made_elsewhere_goes_with_the_other_scenes_and_keeps_its_name_when_none_is_typed()
    {
        using var host = Start("models");

        New(host, "New scene");
        host.Press(Key.Escape);
        New(host, "New scene");
        host.Press(Key.Enter);

        Assert.True(File.Exists(host.Project.FileOf("scene")));
        Assert.True(File.Exists(host.Project.FileOf("scene-2")));
        Assert.Equal("scenes/scene-2.scene", host.Game.Files.Selected);
    }

    [Fact]
    public void Renaming_a_prefab_changes_what_places_it()
    {
        using var host = Start("prefabs/props");

        host.PickFromMenu(ContentGridPanel.ItemId("prefabs/props/torch.prefab"), "Rename");
        Assert.Equal("torch", host.Run.Element(ContentGridPanel.NameId).Value);
        host.Enter("brazier");

        Assert.Equal("prefabs/props/brazier.prefab", host.Game.Files.Selected);
        Assert.Contains("\"prefab\": \"props/brazier\"", host.Project.Read("crypt"));
    }

    [Fact]
    public void The_menu_of_a_file_makes_a_variant_of_a_prefab_and_a_prefab_of_a_scene()
    {
        using var host = Start("prefabs/props");

        host.PickFromMenu(ContentGridPanel.ItemId("prefabs/props/torch.prefab"), "New variant");
        host.Type("torch-blue");
        host.Press(Key.Enter);
        Assert.Equal("crypt", host.Session.Name);
        Assert.Contains("\"torch-blue\": { \"prefab\": \"props/torch\"", host.Project.Read("props/torch-blue.prefab"));

        host.Project.Write("shelf", """{ "entities": { "board": { "transform": {} } } }""");
        host.Game.Files.Enter("scenes");
        host.Run.Ticks(3);
        host.PickFromMenu(ContentGridPanel.ItemId("scenes/shelf.scene"), "Turn into prefab");
        Assert.Equal("prefabs/shelf.prefab", host.Game.Files.Selected);
        Assert.False(File.Exists(host.Project.FileOf("shelf")));
    }

    [Fact]
    public void Says_where_a_prefab_is_placed_and_goes_there()
    {
        using var host = Start("prefabs/props");
        host.Session.Open("props/torch.prefab");
        host.Game.Panels.Show(EditorPanel.Files);
        host.Run.Ticks(2);

        host.Click(ContentGridPanel.ItemId("prefabs/props/torch.prefab"));
        Assert.True(host.Shows("Used in"));
        host.Click(FilePanel.UsedId("crypt"));

        Assert.Equal("crypt", host.Session.Name);
        Assert.Equal(["torch-left", "torch-right"], host.Session.Selection);
        Assert.True(host.Has("scene-view"));
    }

    [Fact]
    public void A_prefab_shows_a_picture_of_all_its_models_where_it_has_them()
    {
        var project = CommandProject.Sample();
        CookedBuild.AddGame(project);
        CookedBuild.Write(project,
            ("models/torch.glb", CookedBuild.Block(new(-0.5f, -0.5f, 0f), new(0.5f, 0.5f, 0f))),
            ("models/flame.glb", CookedBuild.Block(new(-0.5f, -0.5f, 0f), new(0.5f, 0.5f, 0f))));
        var maker = new ThumbnailMaker(ProjectFolder.Of(project.Open().Folder!), CookedBuild.Content(project), project.Open().Folder);
        using (project)
        {
            var item = new ContentItem("prefabs/props/torch.prefab", FileKind.Prefab, 1, default);
            var both = maker.Make(item);
            Assert.NotNull(both.Picture);

            // The bracket alone is another picture, and so is a flame that stands elsewhere.
            project.Commands().Does("scene set props/torch.prefab torch/flame transform.position [2, 0, 0]");
            var apart = maker.Make(item);
            Assert.NotEqual(both.Key, apart.Key);
            Assert.NotEqual(both.Picture!.Rgba, apart.Picture!.Rgba);
            Assert.Null(maker.Make(item with { Path = "prefabs/gone.prefab" }).Picture);
        }
    }
}
