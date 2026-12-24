using Super;
using Super.Ui;
using SuperEditor.Commands;

namespace SuperEditor.Tests.Records;

/// <summary>The fields that are more than one value: vectors, lists and objects, and the ones that name something.</summary>
public class RecordPartsTests
{
    private const string Lamps = """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "effects": {
              "type": ["array", "null"], "default": null,
              "items": {
                "type": "object",
                "properties": {
                  "kind": { "enum": ["glow", "smoke"] },
                  "power": { "type": "integer", "default": 1, "minimum": 1 },
                  "at": { "type": ["array", "null"], "items": { "type": "number" }, "minItems": 3, "maxItems": 3, "default": null, "x-super": { "kind": "vector" } }
                },
                "required": ["kind"]
              }
            },
            "points": { "type": "array", "default": [], "items": { "type": "array", "items": { "type": "number" }, "minItems": 2, "maxItems": 2 } },
            "pair": { "type": "array", "default": ["a"], "items": { "type": "string" }, "minItems": 1, "maxItems": 2 },
            "fuels": { "type": "array", "default": [], "items": { "type": "string", "x-super": { "kind": "ref", "to": ["items"] } } },
            "fade": { "type": "array", "default": [], "items": { "type": "number" }, "x-super": { "kind": "curve" } }
          },
          "required": ["id"]
        }
        """;

    private static RecordHost Lamp(string json, ICommandRunner commands) => RecordHost.Start("lamps/oil", commands, project =>
    {
        string content = Path.Combine(project.Root, "content");
        Directory.CreateDirectory(Path.Combine(content, "lamps"));
        File.WriteAllText(Path.Combine(content, "lamps", "oil.json"), json);
        File.WriteAllText(Path.Combine(content, ".schemas", "lamps.schema.json"), Lamps);
    });

    [Fact]
    public void A_number_of_a_vector_is_sent_with_the_others_as_the_file_has_them_by_then()
    {
        using var host = RecordHost.Start("items/torch");
        string before = host.Text("torch");
        Assert.Equal("-0.2", host.Value("heldAt.y"));

        host.Type("heldAt.x", "0,5");
        host.Rewrite("torch", "[0, -0.2, 0]", "[0, -0.2, 7]");
        host.Press(Key.Enter);

        Assert.Equal(before.Replace("[0, -0.2, 0]", "[0.5, -0.2, 7]"), host.Text("torch"));
    }

    [Fact]
    public void An_edit_of_a_part_is_kept_when_another_record_is_selected()
    {
        using var host = RecordHost.Start("items/torch");
        host.Type("heldAt.x", "3");

        host.Run.Game.Records.Select("content/items/axe.json");
        host.Run.Ticks(3);

        Assert.Contains("\"heldAt\": [3, -0.2, 0]", host.Text("torch"));
        Assert.DoesNotContain("heldAt", host.Text("axe"));
    }

    [Fact]
    public void Adds_a_vector_and_an_object_that_are_not_there_and_reset_takes_them_out()
    {
        using var host = RecordHost.Start("items/axe");
        string before = host.Text("axe");

        host.Click("add:heldAt");
        Assert.Contains("\"heldAt\": [0, 0, 0]", host.Text("axe"));
        host.Click("add:healing");
        Assert.Contains("\"healing\": { \"amount\": 0 }", host.Text("axe"));
        host.Enter("healing.amount", "20");
        Assert.Contains("\"healing\": { \"amount\": 20 }", host.Text("axe"));

        host.Click("reset:healing");
        host.Click("reset:heldAt");

        Assert.Equal(before, host.Text("axe"));
        Assert.True(host.Has("add:healing"));
    }

    [Fact]
    public void Adds_edits_and_removes_the_items_of_a_list()
    {
        using var host = RecordHost.Start("items/axe");
        string before = host.Text("axe");

        host.Enter("tags[1]", "heavy");
        Assert.Contains("\"tags\": [\"wood\", \"heavy\"]", host.Text("axe"));

        // The new item has the keyboard at once.
        host.Click("add:tags");
        host.Run.Input.Type("old");
        host.Press(Key.Enter);
        Assert.Contains("\"tags\": [\"wood\", \"heavy\", \"old\"]", host.Text("axe"));

        host.Click("reset:tags[0]");
        Assert.Contains("\"tags\": [\"heavy\", \"old\"]", host.Text("axe"));
        Assert.Equal("heavy", host.Value("tags[0]"));
        Assert.False(host.Has("edit:tags[2]"));

        for (int i = 0; i < 4; i++)
        {
            host.PressWithControl(Key.Z);
        }

        Assert.Equal(before, host.Text("axe"));
    }

    [Fact]
    public void Edits_the_fields_of_objects_in_a_list()
    {
        const string glow = """{ "kind": "glow", "at": [1, 2, 3] }""";
        var commands = new NotingRunner();
        using var host = Lamp($$"""{ "id": "oil", "effects": [{{glow}}, { "kind": "smoke", "power": 4 }] }""", commands);

        host.Enter("effects[0].power", "6");
        host.Enter("effects[0].at.y", "9");
        host.Click("reset:effects[1].power");
        host.Pick("effects[1].kind", "glow");
        host.Click("reset:effects[0]");
        host.Click("add:effects");

        const string smoke = """{ "kind": "smoke", "power": 4 }""";
        Assert.Equal(
        [
            $$"""set lamps/oil effects [{ "kind": "glow", "power": 6, "at": [1, 2, 3] }, {{smoke}}]""",
            $$"""set lamps/oil effects [{ "kind": "glow", "at": [1, 9, 3] }, {{smoke}}]""",
            $$"""set lamps/oil effects [{{glow}}, { "kind": "smoke" }]""",
            $$"""set lamps/oil effects [{{glow}}, { "kind": "glow", "power": 4 }]""",
            $"set lamps/oil effects [{smoke}]",
            $$"""set lamps/oil effects [{{glow}}, {{smoke}}, { "kind": "glow" }]""",
        ], commands.Lines);
    }

    [Fact]
    public void Edits_a_list_of_vectors_and_keeps_a_list_within_its_length()
    {
        var commands = new NotingRunner();
        using var host = Lamp("""{ "id": "oil", "points": [[1, 2], [3, 4]], "fade": [0, 1] }""", commands);

        host.Enter("points[1].x", "5");
        host.Click("add:points");
        Assert.Equal(["set lamps/oil points [[1, 2], [5, 4]]", "set lamps/oil points [[1, 2], [3, 4], [0, 0]]"], commands.Lines);

        Assert.False(host.Has("reset:pair[0]"));
        host.Rewrite("../lamps/oil", "\"fade\"", "\"pair\": [\"a\", \"b\"], \"fade\"");
        Assert.True(host.Has("reset:pair[0]"));
        Assert.False(host.Has("add:pair"));

        // A curve isn't a list to a person.
        Assert.True(host.Shows("[0,1]"));
        Assert.False(host.Has("add:fade"));
    }

    [Fact]
    public void Shows_a_value_of_another_kind_than_the_field_has_as_it_is()
    {
        using var host = RecordHost.Start("items/odd", new NotingRunner(), project =>
            File.WriteAllText(Path.Combine(project.Root, "content", "items", "odd.json"),
                """{ "id": "odd", "name": "", "kind": "food", "model": "", "heldAt": [1, 2], "healing": 4, "tags": "red" }"""));

        Assert.True(host.Shows("[1,2]"));
        Assert.True(host.Shows("4"));
        Assert.True(host.Shows("\"red\""));
        Assert.False(host.Has("add:tags"));
        Assert.True(host.Has("reset:heldAt"));
    }

    [Fact]
    public void Picks_a_reference_from_the_records_it_can_name()
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/axe", commands);

        host.Click("pick:upgradesTo");
        Assert.True(host.Has("name:bread"));
        host.Click("name:bread");
        Assert.False(host.Has("name-search"));

        host.Click("pick:upgradesTo");
        host.Click("name:");

        Assert.Equal(["set items/axe upgradesTo \"bread\"", "set items/axe upgradesTo null"], commands.Lines);
    }

    [Fact]
    public void Finds_a_model_by_typing_and_the_keys_stay_in_the_popup()
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/axe", commands, project =>
        {
            foreach (string model in new[] { "models/axe.glb", "models/props/Crate.GLTF", "models/props/log.fbx", "models/notes.txt", ".hidden/x.glb" })
            {
                TempFolder.Write(Path.Combine(project.Root, "content", model), "");
            }
        });
        host.Click("pick:model");
        Assert.True(host.Run.Element("name-search").Focused);
        Assert.True(host.Has("name:models/props/log.fbx"));
        Assert.False(host.Has("name:models/notes.txt"));
        Assert.False(host.Has("name:.hidden/x.glb"));

        host.Run.Input.Type("props cr");
        host.Run.Ticks(3);
        Assert.False(host.Has("name:models/axe.glb"));
        host.Press(Key.Enter);
        Assert.Equal(["set items/axe model \"models/props/Crate.GLTF\""], commands.Lines);

        // The arrows go through the names, and Enter takes the one they're at.
        host.Click("pick:model");
        host.Press(Key.Down);
        host.Press(Key.Down);
        host.Press(Key.Enter);
        Assert.Equal(2, commands.Lines.Count);
        Assert.Equal("content/items/axe.json", host.Run.Game.Records.Selected);

        host.Click("pick:model");
        host.Press(Key.Escape);
        host.Press(Key.Escape);
        Assert.False(host.Has("name-search"));
        Assert.Equal(2, commands.Lines.Count);
    }

    [Fact]
    public void Adds_a_picked_name_to_a_list_and_says_when_there_is_nothing_to_pick()
    {
        var commands = new NotingRunner();
        using var host = Lamp("""{ "id": "oil" }""", commands);
        host.Click("add:fuels");
        host.Run.Input.Type("nothing like it");
        host.Run.Ticks(3);
        Assert.True(host.Shows("Nothing matches."));
        host.Press(Key.Escape);
        host.Press(Key.Escape);

        host.Click("add:fuels");
        host.Click("name:torch");
        Assert.Equal(["set lamps/oil fuels [\"torch\"]"], commands.Lines);

        host.Run.Game.Records.Reveal("items/axe");
        host.Run.Ticks(3);
        host.Click("pick:model");
        Assert.True(host.Shows("The project has no models in its content folder."));
    }
}
