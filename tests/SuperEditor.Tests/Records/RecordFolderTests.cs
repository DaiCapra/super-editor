using SuperEditor.Commands;
using SuperEditor.Records;

namespace SuperEditor.Tests.Records;

public sealed class RecordFolderTests : IDisposable
{
    private readonly TempFolder _folder = new();

    private RecordFolder Records => new(new ProjectFolder(_folder.Root));

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Lists_the_folders_that_have_a_schema_in_ordinal_order()
    {
        _folder.WriteFile("content/items/axe.json", """{ "id": "axe" }""");
        _folder.WriteFile("content/enemies/bosses/ogre.json", """{ "id": "ogre" }""");
        _folder.WriteFile("content/Zones/yard.json", """{ "id": "yard" }""");
        _folder.WriteFile("content/models/axe.glb", "");
        Schemas("items", "enemies-bosses", "Zones", "gone");

        Assert.Equal(["Zones", "enemies/bosses", "items"], Records.Catalogs());
    }

    [Fact]
    public void Counts_both_folders_that_one_schema_name_could_mean()
    {
        _folder.WriteFile("content/a-b/one.json", """{ "id": "one" }""");
        _folder.WriteFile("content/a/b/two.json", """{ "id": "two" }""");
        Schemas("a-b");

        Assert.Equal(["a-b", "a/b"], Records.Catalogs());
        Assert.Equal(new RecordFile("a/b", "two", "content/a/b/two.json", "content/.schemas/a-b.schema.json"), Records.Find("a/b/two"));
    }

    [Fact]
    public void Skips_the_scenes_and_folders_that_start_with_a_dot()
    {
        _folder.WriteFile("content/scenes/props/torch.json", "{}");
        _folder.WriteFile("content/.old/items/axe.json", """{ "id": "axe" }""");
        _folder.WriteFile("content/items/scenes/axe.json", """{ "id": "axe" }""");
        Schemas("scenes", "scenes-props", ".old", ".old-items", ".schemas", "items-scenes");

        Assert.Equal(["items/scenes"], Records.Catalogs());
    }

    [Fact]
    public void Takes_a_folder_and_a_schema_whose_names_differ_in_case_for_different_ones()
    {
        _folder.WriteFile("content/Items/axe.json", """{ "id": "axe" }""");
        Schemas("items");

        Assert.Empty(Records.Catalogs());
    }

    [Fact]
    public void Has_no_catalogs_when_there_is_no_content_folder()
    {
        Assert.Empty(Records.Catalogs());
    }

    [Fact]
    public void Finds_a_record_by_its_id_at_any_depth_whatever_its_file_is_called()
    {
        _folder.WriteFile("content/items/tools/a1.json", """
            // A tool.
            { "chopPower": 3, "id": "axe", }
            """);
        Schemas("items");

        var found = Records.Find("items/axe");

        Assert.Equal(new RecordFile("items", "axe", "content/items/tools/a1.json", "content/.schemas/items.schema.json"), found);
        Assert.Equal("items/axe", found.Name);
    }

    [Fact]
    public void Finds_an_id_with_slashes_in_it()
    {
        _folder.WriteFile("content/items/axe.json", """{ "id": "tools/axe" }""");
        Schemas("items");

        Assert.Equal("content/items/axe.json", Records.Find("items/tools/axe").File);
    }

    [Fact]
    public void Looks_in_the_longest_catalog_first_and_then_in_the_shorter_ones()
    {
        _folder.WriteFile("content/enemies/named.json", """{ "id": "bosses/ogre" }""");
        _folder.WriteFile("content/enemies/other.json", """{ "id": "bosses/troll" }""");
        _folder.WriteFile("content/enemies/bosses/ogre.json", """{ "id": "ogre" }""");
        Schemas("enemies", "enemies-bosses");

        Assert.Equal("content/enemies/bosses/ogre.json", Records.Find("enemies/bosses/ogre").File);
        var troll = Records.Find("enemies/bosses/troll");
        Assert.Equal(("enemies", "bosses/troll"), (troll.Catalog, troll.Id));
        Assert.Equal("enemies/bosses has no elf. It has ogre.", Refusal("enemies/bosses/elf"));
    }

    [Theory]
    [InlineData("items/axxe", "items has no axxe. It has axe, bread and rope.")]
    [InlineData("items/Axe", "items has no Axe. It has axe, bread and rope.")]
    [InlineData("items/../enemies/rat", "items has no ../enemies/rat. It has axe, bread and rope.")]
    [InlineData("enemies/rat", "enemies has no rat. It has no records yet.")]
    [InlineData("itms/axe", "There's no catalog itms. The project has enemies and items.")]
    [InlineData("Items/axe", "There's no catalog Items. The project has enemies and items.")]
    [InlineData("../outside/axe", "There's no catalog ... The project has enemies and items.")]
    [InlineData("quests/first", "There's no schema for quests yet. Run the game from its source once, which writes one to content/.schemas.")]
    [InlineData("axe", "axe doesn't name a record. A record is named by its catalog and its id, such as items/axe. The project has enemies and items.")]
    [InlineData("items/", "items/ doesn't name a record. A record is named by its catalog and its id, such as items/axe. The project has enemies and items.")]
    [InlineData("/axe", "/axe doesn't name a record. A record is named by its catalog and its id, such as items/axe. The project has enemies and items.")]
    [InlineData("", "\"\" doesn't name a record. A record is named by its catalog and its id, such as items/axe. The project has enemies and items.")]
    public void Refuses_a_name_that_is_no_record_with_why_and_what_there_is(string name, string why)
    {
        _folder.WriteFile("content/items/rope.json", """{ "id": "rope" }""");
        _folder.WriteFile("content/items/tools/axe.json", """{ "id": "axe" }""");
        _folder.WriteFile("content/items/bread.json", """{ "id": "bread" }""");
        _folder.WriteFile("content/enemies/notes.txt", "None yet.");
        _folder.WriteFile("content/quests/first.json", """{ "id": "first" }""");
        _folder.WriteFile("outside/axe.json", """{ "id": "axe" }""");
        Schemas("items", "enemies");

        Assert.Equal(why, Refusal(name));
    }

    [Fact]
    public void Says_how_a_record_is_named_when_there_are_no_catalogs()
    {
        Assert.Equal(
            "There's no catalog items. The project has none yet. A record is named by its catalog and its id, such as items/axe.",
            Refusal("items/axe"));
        Assert.Equal(
            "axe doesn't name a record. A record is named by its catalog and its id, such as items/axe. The project has no catalogs yet.",
            Refusal("axe"));
    }

    [Fact]
    public void Refuses_an_id_that_two_files_have_but_finds_the_others()
    {
        _folder.WriteFile("content/items/axe.json", """{ "id": "axe" }""");
        _folder.WriteFile("content/items/hatchet.json", """{ "id": "axe" }""");
        _folder.WriteFile("content/items/rope.json", """{ "id": "rope" }""");
        Schemas("items");

        Assert.Equal(
            "content/items/axe.json and content/items/hatchet.json both have the id axe, so it isn't clear which is meant. Change one of them by hand first.",
            Refusal("items/axe"));
        Assert.Equal("content/items/rope.json", Records.Find("items/rope").File);
        Assert.Equal("items has no saw. It has axe and rope.", Refusal("items/saw"));
    }

    [Theory]
    [InlineData("{ \"id\": \"saw\"")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{ "id": 4 }""")]
    [InlineData("""{ "id": "" }""")]
    [InlineData("""{ "id": "\ud800" }""")]
    public void Skips_a_file_it_cannot_read_an_id_from_and_names_the_first_when_the_record_is_not_found(string json)
    {
        _folder.WriteFile("content/items/axe.json", """{ "id": "axe" }""");
        _folder.WriteFile("content/items/broken.json", json);
        _folder.WriteFile("content/items/worse.json", "");
        Schemas("items");

        Assert.Equal("content/items/axe.json", Records.Find("items/axe").File);
        Assert.Equal("items has no saw. It has axe. content/items/broken.json couldn't be read, so its id isn't known.", Refusal("items/saw"));
    }

    [Fact]
    public void Does_not_say_a_catalog_has_no_records_when_it_could_not_read_them()
    {
        _folder.WriteFile("content/items/axe.json", "{");
        Schemas("items");

        Assert.Equal("items has no axe. content/items/axe.json couldn't be read, so its id isn't known.", Refusal("items/axe"));
    }

    [Fact]
    public void Skips_the_files_the_engine_does_not_take_for_records()
    {
        _folder.WriteFile("content/items/cook.json", "{}");
        _folder.WriteFile("content/items/axe.glb.cook.json", "{}");
        _folder.WriteFile("content/items/.axe.json", """{ "id": "axe" }""");
        _folder.WriteFile("content/items/.old/axe.json", """{ "id": "axe" }""");
        Schemas("items");

        Assert.Equal("items has no axe. It has no records yet.", Refusal("items/axe"));
    }

    private string Refusal(string name) => Assert.Throws<CommandRefused>(() => Records.Find(name)).Message;

    private void Schemas(params string[] names)
    {
        foreach (string name in names)
        {
            _folder.WriteFile($"content/.schemas/{name}.schema.json", "{}");
        }
    }
}
