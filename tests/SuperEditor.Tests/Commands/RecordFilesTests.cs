namespace SuperEditor.Tests.Commands;

/// <summary>The commands that make, copy, rename and delete whole records, and the ones that change several.</summary>
public class RecordFilesTests() : ProjectTests(CommandProject.Sample())
{
    private string Item(string id) => Project.ReadFile($"content/items/{id}.json");

    [Fact]
    public void Adds_a_record_with_what_has_no_default()
    {
        Assert.Equal("items/pickaxe is in content/items/pickaxe.json. It still needs model.", Project.Commands().Does("add items/pickaxe").Text);

        Assert.Equal("""
            {
              "$schema": "../.schemas/items.schema.json",
              "id": "pickaxe",
              "name": "",
              "kind": "tool"
            }

            """.ReplaceLineEndings("\n"), Item("pickaxe"));
    }

    [Fact]
    public void Copies_a_record_with_its_comments()
    {
        Project.Commands().Does("copy items/axe hatchet");

        Assert.Equal(Item("axe").Replace("\"id\": \"axe\"", "\"id\": \"hatchet\""), Item("hatchet"));
    }

    [Fact]
    public void Renames_a_record_with_its_file_and_wherever_it_is_named()
    {
        Project.WriteFile("content/.schemas/shops.schema.json", """
            {
              "type": "object",
              "properties": {
                "id": { "type": "string" },
                "sells": { "type": "array", "items": { "type": "string", "x-super": { "kind": "ref", "to": ["items"] } } },
                "best": { "type": "object", "properties": { "item": { "type": "string", "x-super": { "kind": "ref", "to": ["items"] } }, "word": { "type": "string" } } },
                "prices": { "type": "object", "additionalProperties": { "type": "string", "x-super": { "kind": "ref", "to": ["items"] } } }
              }
            }
            """);
        const string smith = """
            {
              "id": "steel-axe",
              "sells": [
                "axe",
                "steel-axe", // Fresh.
              ],
              "best": { "item": "steel-axe", "word": "steel-axe" }, // Steel.
              "prices": { "steel-axe": "steel-axe" }
            }
            """;
        Project.WriteFile("content/shops/smith.json", smith);
        Project.WriteFile("Game/Items.cs", "// One.\nvar axe = items[\"steel-axe\"];\n");
        Project.WriteFile("Game/obj/Made.cs", "\"steel-axe\"");
        var before = Project.Files();
        string steel = Item("steel-axe");
        string axe = Item("axe");

        string answer = Project.Commands().Does("rename items/steel-axe great-axe").Text;

        Assert.Equal("items/steel-axe is now items/great-axe, also in the 2 records that name it.\nThese lines have \"steel-axe\" too and weren't changed:\nGame/Items.cs:2", answer);
        Assert.DoesNotContain("content/items/steel-axe.json", Project.Files().Keys);
        Assert.Equal(steel.Replace("\"id\": \"steel-axe\"", "\"id\": \"great-axe\""), Item("great-axe"));
        Assert.Equal(axe.Replace("\"steel-axe\"", "\"great-axe\""), Item("axe"));
        Assert.Equal(
            smith.Replace("    \"steel-axe\", //", "    \"great-axe\", //").Replace("\"item\": \"steel-axe\"", "\"item\": \"great-axe\"").Replace(": \"steel-axe\" }\n", ": \"great-axe\" }\n").Replace(": \"steel-axe\" }\r\n", ": \"great-axe\" }\r\n"),
            Project.ReadFile("content/shops/smith.json"));

        Project.Commands().Does("undo");
        Assert.Equal(before, Project.Files());
    }

    [Fact]
    public void Leaves_the_file_when_it_is_called_something_else_or_the_name_only_changes_case()
    {
        Project.WriteFile("content/items/a1.json", """{ "id": "saw" }""");

        Project.Commands().Does("rename items/saw fret-saw");
        Project.Commands().Does("rename items/torch Torch");

        Assert.Equal("""{ "id": "fret-saw" }""", Item("a1"));
        Assert.Contains("\"id\": \"Torch\"", Item("torch"));
        Assert.Contains("content/items/torch.json", Project.Files().Keys);
    }

    [Theory]
    [InlineData("add items/axe", "There's a items/axe already, in content/items/axe.json.")]
    [InlineData("copy items/axe bread", "There's a items/bread already, in content/items/bread.json.")]
    [InlineData("rename items/axe bread", "There's a items/bread already, in content/items/bread.json.")]
    [InlineData("add items/a1", "content/items/a1.json is there already, with something else in it.")]
    [InlineData("rename items/axe a1", "content/items/a1.json is there already, with something else in it.")]
    [InlineData("add tools/axe", "There's no catalog tools. The project has items.")]
    [InlineData("remove items/steel-axe", "items/steel-axe is named by items/axe, in upgradesTo. Change that first.")]
    [InlineData("remove [\"items/bread\", \"items/none\"]", "items has no none. It has axe, bread, crypt-key, new, saw, steel-axe and torch.")]
    [InlineData("set [] weight 1", "That isn't a list of names. Several are written like [\"items/axe\", \"items/torch\"].")]
    [InlineData("set [\"items/axe\" weight 1", "That isn't a list of names. Several are written like [\"items/axe\", \"items/torch\"].")]
    [InlineData("unset [\"items/bread\", \"items/crypt-key\"] heldAt", "heldAt isn't set in any of them, so there's nothing to remove.")]
    public void Refuses_what_would_break_something(string command, string why)
    {
        Project.WriteFile("content/items/a1.json", """{ "id": "saw" }""");

        Project.RefusesAndChangesNothing(command, why);
    }

    [Theory]
    [InlineData("../axe")]
    [InlineData("a\\b")]
    [InlineData(".axe")]
    [InlineData("axe.")]
    [InlineData("con")]
    [InlineData("NUL.x")]
    [InlineData("axe.cook")]
    [InlineData("\"\"")]
    [InlineData("\" a\"")]
    public void Refuses_an_id_that_cannot_be_a_file(string id)
    {
        var before = Project.Files();

        Assert.Contains("can't be an id", Project.Commands().Refuses($"copy items/axe {id}"));
        Assert.Contains("can't be an id", Project.Commands().Refuses($"rename items/axe {id}"));

        Assert.Equal(before, Project.Files());
    }

    [Fact]
    public void Several_records_change_together_and_one_undo_takes_that_back()
    {
        var before = Project.Files();
        var commands = Project.Commands();

        Assert.Equal("weight is 2.5 in 3 records, 1 of which had that already.", commands.Does("set [\"items/axe\", \"items/bread\", \"items/crypt-key\"] weight 2.5").Text);
        Assert.Contains("\"weight\": 2.5", Item("bread"));
        Assert.Contains("\"weight\": 2.5", Item("crypt-key"));
        commands.Does("undo");
        Assert.Equal(before, Project.Files());

        Assert.Equal("chopPower in 2 records is back to its default.", commands.Does("unset [\"items/axe\", \"items/bread\", \"items/crypt-key\"] chopPower").Text);
        commands.Does("remove [\"items/axe\", \"items/steel-axe\"]");
        Assert.DoesNotContain("content/items/steel-axe.json", Project.Files().Keys);
        commands.Does("undo");
        commands.Does("undo");
        Assert.Equal(before, Project.Files());
    }

    [Fact]
    public void Undo_leaves_a_new_record_that_was_changed_since()
    {
        Project.Commands().Does("add items/pickaxe");
        Project.WriteFile("content/items/pickaxe.json", """{ "id": "pickaxe", "name": "Mine" }""");

        Assert.Equal("Can't undo add items/pickaxe: content/items/pickaxe.json was changed since, outside the editor.", Project.Commands().Refuses("undo"));

        Project.Commands("claude").Does("set items/pickaxe name \"Theirs\"");
        Assert.Contains("claude", Project.Commands().Refuses("undo"));
        Assert.Contains("Theirs", Item("pickaxe"));
    }
}
