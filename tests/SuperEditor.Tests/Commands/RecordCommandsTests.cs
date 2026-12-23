using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Commands;

public class RecordCommandsTests
{
    /// <summary>A record with a comment in every place one can be.</summary>
    private const string Commented = """
        // The pie.
        {
          /* For text editors. */
          "$schema": "../.schemas/items.schema.json",
          "id": "pie", // what others call it
          "name": /* in the bag */ "Pie",
          "kind": "food",
          "model": "models/pie.glb",
          // It's hard.
          "chopPower": /* hp */ 2, // for now
          // It's hot.
          "healing": {
            // A lot.
            "amount": 40, // of a hundred
            "seconds": 9, /* slowly */
          },
        }

        """;

    /// <summary>A schema with an object in an object, a dictionary, a type that holds itself, and a value it says nothing about.</summary>
    private const string Shops = """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "owner": {
              "type": "object",
              "properties": {
                "first": { "type": "string", "default": "" },
                "home": {
                  "type": "object",
                  "properties": { "street": { "default": "" }, "number": { "default": 0 }, "floor": { "default": 0 } },
                  "default": {}
                },
                "last": { "type": "string", "default": "" }
              },
              "default": {}
            },
            "prices": { "type": "object", "additionalProperties": { "type": "integer" }, "default": {} },
            "branch": { "$ref": "#", "default": null },
            "sign": { "type": "object", "properties": { "text": { "type": "string" } }, "default": {} },
            "extra": true
          },
          "required": ["id"]
        }
        """;

    [Theory]
    [InlineData("chopPower", "/* hp */ 2", "/* hp */ 7", "7")]
    [InlineData("healing.amount", "40", "55", "55")]
    [InlineData("name", "\"Pie\"", "\"Old pie\"", "\"Old pie\"")]
    public void Changes_only_the_line_of_the_value_in_a_file_full_of_comments(string field, string was, string now, string json)
    {
        using var project = CommandProject.Sample();
        string file = Write(project, "content/items/pie.json", Commented);

        project.Commands().Does($"set items/pie {field} {json}");

        Assert.Equal(Commented.Replace(was, now), File.ReadAllText(file));
    }

    [Fact]
    public void Unsetting_takes_only_the_line_of_the_value_out_of_a_file_full_of_comments()
    {
        using var project = CommandProject.Sample();
        string file = Write(project, "content/items/pie.json", Commented);

        project.Commands().Does("unset items/pie healing.seconds");

        Assert.Equal(Commented.Replace("    \"seconds\": 9, /* slowly */\n", ""), File.ReadAllText(file));
    }

    [Theory]
    [InlineData("set items/axe chopPower 4", "items/axe: chopPower is 4.")]
    [InlineData("set items/axe name \"Big axe\"", "items/axe: name is \"Big axe\".")]
    [InlineData("set items/bread healing.amount 20", "items/bread: healing.amount is 20.")]
    [InlineData("set items/bread healing null", "items/bread: healing is null.")]
    [InlineData("unset items/axe chopPower", "items/axe: chopPower is back to its default.")]
    [InlineData("unset items/bread healing.seconds", "items/bread: healing.seconds is back to its default.")]
    [InlineData("unset items/bread healing", "items/bread: healing is back to its default.")]
    public void Answers_in_one_line_that_says_what_the_value_is_now(string command, string answer)
    {
        using var project = CommandProject.Sample();

        Assert.Equal(answer, project.Commands().Does(command).Text);
    }

    [Theory]
    [InlineData("set items/axe chopPower 3", "items/axe: chopPower is already 3.")]
    [InlineData("set items/axe weight 2.50", "items/axe: weight is already 2.50.")]
    [InlineData("set items/bread healing {\"seconds\":5,\"amount\":15}", "items/bread: healing is already {\"seconds\":5,\"amount\":15}.")]
    public void Says_so_and_records_nothing_when_the_value_is_already_that(string command, string answer)
    {
        using var project = CommandProject.Sample();
        var before = project.Files();

        Assert.Equal(answer, project.Commands().Does(command).Text);

        Assert.Equal(before, project.Files());
        Assert.False(File.Exists(project.State("journal.jsonl")));
    }

    [Theory]
    [InlineData("99")]
    [InlineData("-1")]
    [InlineData("\"a lot\"")]
    public void Writes_a_value_the_schema_does_not_allow_as_it_is_asked(string json)
    {
        using var project = CommandProject.Sample();
        string file = Path.Combine(project.Root, "content/items/axe.json");
        string before = File.ReadAllText(file);

        Assert.Equal($"items/axe: chopPower is {json}.", project.Commands().Does($"set items/axe chopPower {json}").Text);

        Assert.Equal(before.Replace("\"chopPower\": 3,", $"\"chopPower\": {json},"), File.ReadAllText(file));
    }

    [Theory]
    [InlineData("set items/axxe chopPower 4", "items has no axxe. It has axe, bread, crypt-key, steel-axe and torch.")]
    [InlineData("set items/axe chopPowr 4", "items/axe has no field chopPowr. Its fields are id, name, kind, model, chopPower, weight, stackable, heldAt, upgradesTo, healing and tags.")]
    [InlineData("unset items/axe chopPowr", "items/axe has no field chopPowr. Its fields are id, name, kind, model, chopPower, weight, stackable, heldAt, upgradesTo, healing and tags.")]
    [InlineData("set items/axe ChopPower 4", "items/axe has no field ChopPower. Its fields are id, name, kind, model, chopPower, weight, stackable, heldAt, upgradesTo, healing and tags.")]
    [InlineData("set items/bread healing.amout 4", "healing has no field amout. Its fields are amount and seconds.")]
    [InlineData("unset items/bread healing.amout", "healing has no field amout. Its fields are amount and seconds.")]
    [InlineData("set items/axe chopPower.x 4", "chopPower holds no fields, so there's no x in it. Set it as a whole.")]
    [InlineData("set items/axe tags.0 \"iron\"", "tags holds no fields, so there's no 0 in it. Set it as a whole.")]
    [InlineData("set items/bread healing.amount.x 4", "healing.amount holds no fields, so there's no x in it. Set it as a whole.")]
    [InlineData("set items/bread healing..amount 4", "healing..amount doesn't name a field. A field of the record comes first and a dot goes before each name in it, such as healing.amount.")]
    [InlineData("unset items/bread healing.", "healing. doesn't name a field. A field of the record comes first and a dot goes before each name in it, such as healing.amount.")]
    [InlineData("set items/bread \"\" 4", "\"\" doesn't name a field. A field of the record comes first and a dot goes before each name in it, such as healing.amount.")]
    [InlineData("set items/axe id \"hatchet\"", "Other records name items/axe by its id, so changing it here would break them. Change it by hand, along with the records that name it.")]
    [InlineData("unset items/axe id", "Other records name items/axe by its id, so changing it here would break them. Change it by hand, along with the records that name it.")]
    [InlineData("set items/axe $schema \"x\"", "$schema isn't one of the record's fields: it says which schema a text editor uses for the file. Change it by hand.")]
    [InlineData("unset items/axe $schema", "$schema isn't one of the record's fields: it says which schema a text editor uses for the file. Change it by hand.")]
    [InlineData("set items/axe name axe", "axe isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("set items/axe chopPower 4 5", "4 5 isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("set items/axe chopPower", "set needs more after it. It's written set <record> <field> <json>, such as set items/axe chopPower 4.")]
    [InlineData("unset items/axe chopPower 4", "unset doesn't take 4 at its end. It's written unset <record> <field>, such as unset items/axe chopPower.")]
    [InlineData("unset items/axe name", "items/axe: name has no default, so it has to stay.")]
    [InlineData("unset items/bread healing.amount", "items/bread: healing.amount has no default, so it has to stay.")]
    [InlineData("unset items/crypt-key weight", "items/crypt-key: weight isn't set, so there's nothing to remove.")]
    [InlineData("unset items/axe healing.seconds", "items/axe: healing.seconds isn't set, so there's nothing to remove.")]
    [InlineData("unset items/axe healing.amount", "items/axe: healing.amount isn't set, so there's nothing to remove.")]
    public void Refuses_with_why_and_what_would_work_and_changes_nothing(string command, string why)
    {
        using var project = CommandProject.Sample();

        RefusesAndChangesNothing(project, command, why);
    }

    [Fact]
    public void Refuses_a_field_inside_one_that_is_null()
    {
        using var project = CommandProject.Sample();
        Write(project, "content/items/pie.json", """{ "id": "pie", "healing": null }""");

        RefusesAndChangesNothing(project, "set items/pie healing.amount 5", "healing in content/items/pie.json isn't an object, so there's no amount in it. Set it as a whole.");
        RefusesAndChangesNothing(project, "unset items/pie healing.amount", "items/pie: healing.amount isn't set, so there's nothing to remove.");
    }

    [Theory]
    [InlineData("set shops/inn sign.txt 1", "sign has no field txt. Its only field is text.")]
    [InlineData("set shops/inn extra.a 1", "extra holds no fields, so there's no a in it. Set it as a whole.")]
    [InlineData("set shops/inn prices.ale.low 1", "prices.ale holds no fields, so there's no low in it. Set it as a whole.")]
    [InlineData("set shops/inn owner.home.town 1", "owner.home has no field town. Its fields are street, number and floor.")]
    [InlineData("set shops/inn branch.sine 1", "branch has no field sine. Its fields are id, owner, prices, branch, sign and extra.")]
    [InlineData("unset shops/inn prices.ale", "shops/inn: prices.ale isn't set, so there's nothing to remove.")]
    public void Names_the_field_that_has_no_such_field(string command, string why)
    {
        using var project = Shop("""{ "id": "inn" }""");

        RefusesAndChangesNothing(project, command, why);
    }

    [Theory]
    [InlineData("{ \"type\": ", "content/.schemas/shops.schema.json can't be read, so which fields shops/inn has isn't known. The schema isn't JSON: ")]
    [InlineData("[]", "content/.schemas/shops.schema.json can't be read, so which fields shops/inn has isn't known. The schema isn't an object.")]
    [InlineData("{}", "shops/inn has no field owner. content/.schemas/shops.schema.json names no fields.")]
    public void Refuses_when_the_schema_says_nothing_it_can_use(string schema, string why)
    {
        using var project = Shop("""{ "id": "inn" }""", schema);
        var before = project.Files();

        Assert.StartsWith(why, project.Commands().Refuses("set shops/inn owner {}"));
        Assert.StartsWith(why, project.Commands().Refuses("unset shops/inn owner"));

        Assert.Equal(before, project.Files());
        Assert.False(File.Exists(project.State("journal.jsonl")));
    }

    [Fact]
    public void Refuses_when_the_schema_is_not_text_and_names_it()
    {
        using var project = Shop("""{ "id": "inn" }""");
        File.WriteAllBytes(Path.Combine(project.Root, "content/.schemas/shops.schema.json"), [(byte)'{', 0xff, (byte)'}']);

        RefusesAndChangesNothing(
            project,
            "set shops/inn owner {}",
            "content/.schemas/shops.schema.json can't be read, so which fields shops/inn has isn't known. shops.schema.json isn't UTF-8 text. Save it as UTF-8 in a text editor first.");
    }

    [Fact]
    public void Refuses_when_the_schema_went_away_after_the_record_was_found()
    {
        using var project = Shop("""{ "id": "inn" }""");
        var scenes = new SceneFolder(project.Scenes);
        var folder = new ProjectFolder(project.Root);
        var values = new RecordedValues(folder);
        var command = new RecordSetCommand();
        var call = new CommandCall(new CommandArguments(command, ""), scenes, folder, values, new CommandHistory([], "daniel", values));
        var record = new RecordFolder(folder).Find("shops/inn");

        File.Delete(Path.Combine(project.Root, record.SchemaFile));

        Assert.Equal(
            "content/.schemas/shops.schema.json is gone, so which fields shops/inn has isn't known. Run the game from its source once, which writes it.",
            Assert.Throws<CommandRefused>(() => RecordValue.Of(call, record, "owner")).Message);
    }

    [Fact]
    public void Puts_new_fields_where_the_schema_has_them_and_leaves_the_schemas_own_key_first()
    {
        using var project = CommandProject.Sample();
        string file = Write(project, "content/items/pie.json", """
            {
              "$schema": "../.schemas/items.schema.json",
              "id": "pie",
              // What it does.
              "chopPower": 2,
              "stackable": true,
            }
            """);
        var before = project.Files();
        var commands = project.Commands();

        commands.Does("set items/pie tags [\"hot\"]");
        commands.Does("set items/pie weight 0.5");
        commands.Does("set items/pie healing.seconds 3");
        commands.Does("set items/pie healing.amount 40");
        commands.Does("set items/pie name \"Pie\"");

        Assert.Equal("""
            {
              "$schema": "../.schemas/items.schema.json",
              "id": "pie",
              "name": "Pie",
              // What it does.
              "chopPower": 2,
              "weight": 0.5,
              "stackable": true,
              "healing": { "amount": 40, "seconds": 3 },
              "tags": ["hot"],
            }
            """, File.ReadAllText(file));
        UndoneAndRedone(project, before, 5);
    }

    [Fact]
    public void Puts_a_field_before_all_others_but_after_the_schemas_own_key()
    {
        using var project = Shop("""
            {
              "$schema": "../.schemas/shops.schema.json",
              "extra": 1,
              "id": "inn"
            }
            """);

        project.Commands().Does("set shops/inn owner {}");

        Assert.Equal("""
            {
              "$schema": "../.schemas/shops.schema.json",
              "owner": {},
              "extra": 1,
              "id": "inn"
            }
            """, Inn(project));
    }

    [Fact]
    public void Puts_new_fields_inside_others_in_the_schemas_order_at_every_depth()
    {
        using var project = Shop("""
            {
              "id": "inn",
              "owner": {
                "first": "Ada",
                "last": "Moss",
              },
              "extra": 1,
            }
            """);
        var before = project.Files();
        var commands = project.Commands();

        commands.Does("set shops/inn owner.home.number 4");
        commands.Does("set shops/inn owner.home.floor 2");
        commands.Does("set shops/inn owner.home.street \"Mill Lane\"");
        commands.Does("set shops/inn branch.owner.last \"Reed\"");
        commands.Does("set shops/inn branch.owner.first \"Bo\"");

        Assert.Equal(["id", "owner", "branch", "extra"], Keys(project));
        Assert.Equal(["first", "home", "last"], Keys(project, "owner"));
        Assert.Equal(["street", "number", "floor"], Keys(project, "owner", "home"));
        Assert.Equal(["first", "last"], Keys(project, "branch", "owner"));
        UndoneAndRedone(project, before, 5);
    }

    [Fact]
    public void Adds_an_entry_of_a_dictionary_last_whatever_it_is_called_and_takes_it_out()
    {
        using var project = Shop("""{ "id": "inn", "prices": { "stew": 4 } }""");
        var commands = project.Commands();

        Assert.Equal("shops/inn: prices.ale is 2.", commands.Does("set shops/inn prices.ale 2").Text);
        Assert.Equal("""{ "id": "inn", "prices": { "stew": 4, "ale": 2 } }""", Inn(project));

        Assert.Equal("shops/inn: prices.stew is no longer set.", commands.Does("unset shops/inn prices.stew").Text);
        Assert.Equal("""{ "id": "inn", "prices": { "ale": 2 } }""", Inn(project));
    }

    [Fact]
    public void Only_the_records_own_id_is_left_alone()
    {
        using var project = Shop("""{ "id": "inn", "branch": { "id": "barn" } }""");

        project.Commands().Does("set shops/inn branch.id \"mill\"");

        Assert.Equal("""{ "id": "inn", "branch": { "id": "mill" } }""", Inn(project));
    }

    [Fact]
    public void Undo_puts_every_byte_back_after_any_field_of_the_sample_is_unset_and_setting_it_again_puts_it_in_its_place()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();
        var commands = project.Commands();
        int unset = 0;
        foreach (string file in before.Keys.Where(name => name.StartsWith("content/items/", StringComparison.Ordinal)))
        {
            string full = Path.Combine(project.Root, file);
            string text = File.ReadAllText(full);
            string record = $"items/{Path.GetFileNameWithoutExtension(file)}";
            var keys = JsonValues.Keys(JsonText.Get(text, []));
            var fields = keys.Except(["$schema", "id", "name", "kind", "model"]);
            foreach (string field in keys.Contains("healing") ? fields.Append("healing.seconds") : fields)
            {
                commands.Does($"unset {record} {field}");
                var after = project.Files();
                Assert.NotEqual(before, after);
                commands.Does("undo");
                Assert.True(before[file] == project.Files()[file], $"{record} {field}");
                commands.Does("redo");
                Assert.Equal(after, project.Files());

                commands.Does($"set {record} {field} {JsonText.Get(text, field.Split('.'))}");
                Assert.Equal(keys, JsonValues.Keys(JsonText.Get(File.ReadAllText(full), [])));
                commands.Does("undo");
                commands.Does("undo");
                Assert.Equal(before, project.Files());
                unset++;
            }
        }

        Assert.Equal(17, unset);
    }

    [Fact]
    public void Changes_the_file_that_has_the_id_whatever_that_is_called()
    {
        using var project = CommandProject.Sample();
        string file = Write(project, "content/items/tools/a1.json", """{ "id": "saw", "weight": 1.5 }""");
        string other = Write(project, "content/items/saw.json", """{ "id": "old-saw", "weight": 1.5 }""");

        project.Commands().Does("set items/saw weight 2");

        Assert.Equal("""{ "id": "saw", "weight": 2 }""", File.ReadAllText(file));
        Assert.Equal("""{ "id": "old-saw", "weight": 1.5 }""", File.ReadAllText(other));
    }

    [Fact]
    public void Names_with_spaces_are_written_in_quotes()
    {
        using var project = CommandProject.Sample();
        string file = Write(project, "content/items/saw.json", """{ "id": "old saw", "weight": 1.5 }""");

        Assert.Equal("items/old saw: weight is 2.", project.Commands().Does("set \"items/old saw\" weight 2").Text);

        Assert.Equal("""{ "id": "old saw", "weight": 2 }""", File.ReadAllText(file));
    }

    private static void RefusesAndChangesNothing(TempProject project, string command, string why)
    {
        var before = project.Files();

        Assert.Equal(why, project.Commands().Refuses(command));

        Assert.Equal(before, project.Files());
        Assert.False(File.Exists(project.State("journal.jsonl")));
    }

    /// <summary>Undoes this many commands, which gives the files as they were, and does them again.</summary>
    private static void UndoneAndRedone(TempProject project, SortedDictionary<string, string> before, int count)
    {
        var after = project.Files();
        foreach (var (way, files) in new[] { ("undo", before), ("redo", after) })
        {
            for (int i = 0; i < count; i++)
            {
                project.Commands().Does(way);
            }

            Assert.Equal(files, project.Files());
        }
    }

    /// <summary>A project with one record, <c>shops/inn</c>.</summary>
    private static TempProject Shop(string inn, string schema = Shops)
    {
        var project = new TempProject();
        Write(project, "content/.schemas/shops.schema.json", schema);
        Write(project, "content/shops/inn.json", inn);
        return project;
    }

    private static string Inn(TempProject project) => File.ReadAllText(Path.Combine(project.Root, "content/shops/inn.json"));

    private static IReadOnlyList<string> Keys(TempProject project, params string[] at) => JsonValues.Keys(JsonText.Get(Inn(project), at));

    private static string Write(TempProject project, string name, string text) => TempFolder.Write(Path.Combine(project.Root, name), text);
}
