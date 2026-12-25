using Super;
using SuperEditor.Commands;

namespace SuperEditor.Tests.Records;

/// <summary>A dictionary in the form, which is a row for each key.</summary>
public class RecordDictionaryTests
{
    private static readonly string Shops = RecordHost.Schema("""
        "prices": { "type": "object", "default": {}, "additionalProperties": { "type": "integer", "minimum": 0 } },
        "guards": {
          "type": ["object", "null"], "default": null,
          "additionalProperties": {
            "type": "object",
            "properties": {
              "mood": { "enum": ["calm", "angry"] },
              "power": { "type": "integer", "default": 1 },
              "tags": { "type": "array", "default": [], "items": { "type": "string" } }
            },
            "required": ["mood"]
          }
        },
        "best": { "type": "object", "default": {}, "additionalProperties": { "type": "string", "x-super": { "kind": "ref", "to": ["items"] } } },
        "doors": { "type": "object", "default": {}, "additionalProperties": { "type": "array", "items": { "type": "number" }, "minItems": 3, "maxItems": 3, "x-super": { "kind": "vector" } } },
        "extra": { "type": "object", "default": {}, "additionalProperties": true },
        "newer": { "type": "object", "default": {}, "additionalProperties": { "type": "integer" }, "x-super": { "kind": "sparkles" } }
        """);

    private const string Commented = """
        {
          "id": "smith",
          "prices": {
            // The good one.
            "axe": 30, // Coins.
            "torch": 2,
            // For the crypt.
            "crypt.key": 90 // Too much?
          }
        }

        """;

    private static RecordHost Shop(string json, ICommandRunner? commands = null) => RecordHost.StartOn("shops/smith", json.ReplaceLineEndings("\n"), commands, Shops);

    private static RecordHost Shop(ICommandRunner? commands = null) => Shop("""{ "id": "smith", "prices": { "axe": 30, "torch": 2 } }""", commands);

    [Fact]
    public void Every_key_is_a_row_with_the_editor_of_its_value()
    {
        using var host = Shop("""
            {
              "id": "smith",
              "prices": { "axe": 30, "crypt.key": 90 },
              "guards": { "bo": { "mood": "calm" } },
              "best": { "summer": "axe" },
              "doors": { "back": [1, 2, 3] }
            }
            """, new NotingRunner());

        Assert.Equal("axe", host.Value("prices.axe:key"));
        Assert.Equal("30", host.Value("prices.axe"));
        Assert.Equal("90", host.Value("prices.crypt.key"));
        Assert.Equal("1", host.Value("guards.bo.power"));
        Assert.True(host.Has("pick:best.summer"));
        Assert.Equal("2", host.Value("doors.back.y"));
        Assert.True(host.Run.FrameOf("field:prices.axe").Y < host.Run.FrameOf("field:prices.crypt.key").Y);
    }

    [Fact]
    public void An_edit_keeps_the_other_lines_and_the_comments()
    {
        using var host = Shop(Commented);
        string before = host.Text("shops/smith");

        host.Enter("prices.axe", "35");
        host.Enter("prices.crypt.key", "80");
        Assert.Equal(before.Replace("30", "35").Replace("90", "80"), host.Text("shops/smith"));

        host.Undo(2);
        Assert.Equal(before, host.Text("shops/smith"));
    }

    [Fact]
    public void Another_key_takes_the_place_and_the_comments_of_the_old_one()
    {
        using var host = Shop(Commented);
        string before = host.Text("shops/smith");

        host.Enter("prices.axe:key", " hatchet ");
        Assert.Equal(before.Replace("\"axe\"", "\"hatchet\""), host.Text("shops/smith"));
        Assert.Equal("30", host.Value("prices.hatchet"));
        Assert.False(host.Has("field:prices.axe"));

        host.Undo();
        Assert.Equal(before, host.Text("shops/smith"));
        Assert.Equal("axe", host.Value("prices.axe:key"));
    }

    [Fact]
    public void Removes_a_row_and_leaves_the_others()
    {
        using var host = Shop(Commented);
        string before = host.Text("shops/smith");

        host.Click("reset:prices.torch");
        Assert.Equal(before.Replace("    \"torch\": 2,\n", ""), host.Text("shops/smith"));

        host.Undo();
        Assert.Equal(before, host.Text("shops/smith"));
    }

    [Fact]
    public void Adds_a_row_for_the_key_that_is_typed_and_then_its_value_has_the_keyboard()
    {
        using var host = Shop(Commented);
        string before = host.Text("shops/smith");

        host.Click("add:prices");
        host.Type("bread");
        host.Press(Key.Enter);
        Assert.False(host.Has("edit:prices:key"));
        Assert.Contains("    \"crypt.key\": 90, // Too much?\n    \"bread\": 0\n  }", host.Text("shops/smith"));

        host.Enter("4");
        Assert.Contains("    \"bread\": 4\n", host.Text("shops/smith"));

        host.Undo(2);
        Assert.Equal(before, host.Text("shops/smith"));
    }

    [Fact]
    public void Each_edit_is_one_command_with_the_whole_dictionary()
    {
        using var host = Shop(new NotingRunner());

        host.Enter("prices.axe", "31");
        host.Enter("prices.axe:key", "hatchet");
        host.Click("reset:prices.axe");
        host.Click("add:prices");
        host.Type("bread");
        host.Press(Key.Enter);

        Assert.Equal(
        [
            """set shops/smith prices { "axe": 31, "torch": 2 }""",
            """set shops/smith prices { "hatchet": 30, "torch": 2 }""",
            """set shops/smith prices { "torch": 2 }""",
            """set shops/smith prices { "axe": 30, "torch": 2, "bread": 0 }""",
        ], host.Commands.Lines);
    }

    [Fact]
    public void A_key_that_is_there_already_is_refused()
    {
        using var host = Shop(new NotingRunner());

        host.Enter("prices.axe:key", "torch");
        Assert.True(host.Has("refused:prices.axe"));
        Assert.True(host.Shows("torch is there already."));
        Assert.Equal("axe", host.Value("prices.axe:key"));

        host.Click("add:prices");
        host.Type("axe");
        host.Press(Key.Enter);
        Assert.True(host.Shows("axe is there already."));
        Assert.True(host.Has("edit:prices:key"));
        Assert.Empty(host.Commands.Lines);

        // Another one is fine, and no key at all is no edit.
        host.Type("s");
        host.Press(Key.Enter);
        host.Enter("prices.axe:key", "");
        Assert.Equal(["""set shops/smith prices { "axe": 30, "torch": 2, "axes": 0 }"""], host.Commands.Lines);
    }

    [Fact]
    public void Going_from_a_key_to_its_value_renames_it_and_the_value_has_the_keyboard()
    {
        using var host = Shop();

        host.Type("prices.axe:key", "hatchet");
        host.Click("edit:prices.axe");
        Assert.Contains("{ \"hatchet\": 30, \"torch\": 2 }", host.Text("shops/smith"));
        host.Enter("31");
        Assert.Contains("{ \"hatchet\": 31, \"torch\": 2 }", host.Text("shops/smith"));

        host.Undo(2);
        Assert.Contains("{ \"axe\": 30, \"torch\": 2 }", host.Text("shops/smith"));
    }

    [Fact]
    public void Edits_a_dictionary_of_objects_that_was_not_there()
    {
        using var host = Shop();

        host.Click("add:guards");
        host.Type("bo");
        host.Press(Key.Enter);
        host.Enter("guards.bo.power", "5");
        host.Pick("guards.bo.mood", "angry");
        host.Click("add:guards.bo.tags");
        host.Enter("tall");
        Assert.Contains("""
            "guards": { "bo": { "mood": "angry", "power": 5, "tags": ["tall"] } }
            """, host.Text("shops/smith"));

        host.Click("reset:guards.bo.power");
        host.Click("reset:guards.bo");
        Assert.Contains("\"guards\": {}", host.Text("shops/smith"));
        host.Click("reset:guards");
        Assert.DoesNotContain("guards", host.Text("shops/smith"));
    }

    [Fact]
    public void Asks_what_is_under_a_new_key_when_only_a_person_can_say()
    {
        using var host = Shop("""{ "id": "smith" }""", new NotingRunner());

        host.Click("add:best");
        host.Type("winter");
        host.Press(Key.Enter);
        Assert.Empty(host.Commands.Lines);
        host.Click("name:torch");
        Assert.Equal(["""set shops/smith best { "winter": "torch" }"""], host.Commands.Lines);

        host.Click("add:doors");
        host.Type("back");
        host.Press(Key.Enter);
        Assert.Equal("""set shops/smith doors { "back": [0, 0, 0] }""", host.Commands.Lines[^1]);
    }

    [Fact]
    public void Folds_as_a_whole_and_an_object_in_it_by_its_key()
    {
        using var host = Shop("""{ "id": "smith", "guards": { "bo": { "mood": "calm" }, "al": { "mood": "calm" } }, "best": { "summer": "axe" } }""", new NotingRunner());

        host.Click("fold:guards.bo");
        Assert.False(host.Has("field:guards.bo.mood"));
        Assert.True(host.Has("field:guards.al.mood"));
        host.Click("fold:guards");
        Assert.False(host.Has("field:guards.al"));

        // A reference in it unfolds as it does anywhere in the form.
        host.Click("fold:best.summer");
        host.Enter("best.summer>axe>weight", "4");
        Assert.Equal(["set items/axe weight 4"], host.Commands.Lines);
    }

    [Fact]
    public void One_that_has_to_be_set_starts_empty_in_a_new_record()
    {
        string schema = RecordHost.Schema(""" "prices": { "type": "object", "additionalProperties": { "type": "integer" } } """, "prices");
        using var host = RecordHost.StartOn("shops/smith", """{ "id": "smith", "prices": {} }""", schema: schema);

        Assert.True(host.Game.Commands.Run("add shops/baker").Ok);
        Assert.Contains("\"prices\": {}", host.Text("shops/baker"));
    }

    [Fact]
    public void What_it_can_not_show_as_rows_stays_as_it_is_in_the_file()
    {
        using var host = Shop("""{ "id": "smith", "prices": [1, 2], "extra": { "any": [true] }, "newer": { "a": 1 } }""", new NotingRunner());

        Assert.True(host.Shows("[1,2]"));
        Assert.True(host.Shows("""{"any":[true]}"""));
        Assert.True(host.Shows("""{"a":1}"""));
        Assert.All(["prices", "extra", "newer"], field => Assert.False(host.Has("add:" + field)));
    }
}
