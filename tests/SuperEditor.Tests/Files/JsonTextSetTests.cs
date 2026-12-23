using SuperEditor.Files;

namespace SuperEditor.Tests.Files;

public class JsonTextSetTests
{
    private static readonly string[] Order = ["position", "rotation", "scale"];

    [Fact]
    public void Replaces_a_value_where_it_stands_and_changes_nothing_else()
    {
        const string text = """
            // A room somebody keeps by hand.
            {
              "$schema" : "../.schemas/scene.json",


              "entities": {
                /* The way in.
                   It opens with the lever. */
                "door":   {
                  "model":"models/door.glb",   // from the shop
                    "transform": { "position" :[ 0,0,   4.5 ] /* the front */, "scale": 2 },

                  // Nobody knows why.
                  "opens-with": "lever"
                },
            	"rug": { },
              }
            }

            // The end.

            """;

        string changed = JsonText.Set(text, ["entities", "door", "transform", "position"], "[1, 0, 2]");

        string[] before = text.Split('\n');
        string[] after = changed.Split('\n');
        Assert.Equal(before.Length, after.Length);
        int line = Assert.Single(Enumerable.Range(0, before.Length), i => before[i] != after[i]);
        Assert.Equal(before[line].Replace("[ 0,0,   4.5 ]", "[1, 0, 2]"), after[line]);
    }

    [Fact]
    public void Replaces_a_value_written_over_several_lines()
    {
        const string text = """
            {
              "path": [
                1, // one
                2,
              ],
              "loop": true,
            }
            """;

        Assert.Equal(
            """
            {
              "path": [],
              "loop": true,
            }
            """,
            JsonText.Set(text, ["path"], "[]"));
    }

    [Theory]
    [InlineData("""{ "a": 1 }""", "a", "1")]
    [InlineData("""{"a":[ 1,2 ,3 ]}""", "a", "[ 1,2 ,3 ]")]
    [InlineData("""{ "a": { "b": 1, /* two */ }, }""", "a", """{ "b": 1, /* two */ }""")]
    public void Leaves_the_text_as_it_was_when_the_value_is_the_one_it_has(string text, string key, string value)
    {
        Assert.Equal(text, JsonText.Set(text, [key], value));
    }

    [Fact]
    public void Replaces_the_last_of_a_key_that_is_written_twice()
    {
        Assert.Equal("""{ "a": 1, "a": 3 }""", JsonText.Set("""{ "a": 1, "a": 2 }""", ["a"], "3"));
    }

    [Theory]
    [InlineData("""{ "position": [0, 0, 4.5] }""", """{ "position": [0, 0, 4.5], "rotation": [0, 90, 0] }""")]
    [InlineData("""{ "position": [0, 0, 4.5], }""", """{ "position": [0, 0, 4.5], "rotation": [0, 90, 0], }""")]
    [InlineData("""{"position":[0,0,4.5]}""", """{"position":[0,0,4.5],"rotation":[0, 90, 0]}""")]
    [InlineData("""{"position": 1,"model": 2}""", """{"position": 1,"model": 2,"rotation": [0, 90, 0]}""")]
    [InlineData("""{ "position" : 1 }""", """{ "position" : 1, "rotation" : [0, 90, 0] }""")]
    [InlineData("""{ "position": 1 /* here */ }""", """{ "position": 1 /* here */, "rotation": [0, 90, 0] }""")]
    [InlineData("""{ "scale": 2 }""", """{ "rotation": [0, 90, 0], "scale": 2 }""")]
    [InlineData("""{ "position": 1, "scale": 2 }""", """{ "position": 1, "rotation": [0, 90, 0], "scale": 2 }""")]
    [InlineData("""{ "position": 1, /* size */ "scale": 2 }""", """{ "position": 1, "rotation": [0, 90, 0], /* size */ "scale": 2 }""")]
    [InlineData("""{"position":1,"scale":2}""", """{"position":1,"rotation":[0, 90, 0],"scale":2}""")]
    [InlineData("""{}""", """{ "rotation": [0, 90, 0] }""")]
    [InlineData("""{ }""", """{ "rotation": [0, 90, 0] }""")]
    [InlineData("""{ /* still */ }""", """{ /* still */ "rotation": [0, 90, 0] }""")]
    public void Adds_a_key_to_an_object_on_one_line_in_its_own_spacing(string text, string expected)
    {
        Assert.Equal(expected, JsonText.Set(text, ["rotation"], "[0, 90, 0]", Order));
    }

    [Fact]
    public void Keeps_an_object_on_one_line_when_one_of_its_values_goes_over_several()
    {
        const string text = """
            { "path": [
              1,
            ] }
            """;

        Assert.Equal(
            """
            { "path": [
              1,
            ], "loop": true }
            """,
            JsonText.Set(text, ["loop"], "true"));
    }

    [Fact]
    public void Adds_a_key_to_an_object_over_several_lines_on_a_line_of_its_own()
    {
        const string text = """
            {
              "door": {
                "model": "models/door.glb", // from the shop
                // Nothing else yet.
              },
              "rug": {},
            }
            """;

        Assert.Equal(
            """
            {
              "door": {
                "model": "models/door.glb", // from the shop
                "static": {},
                // Nothing else yet.
              },
              "rug": {},
            }
            """,
            JsonText.Set(text, ["door", "static"], "{}"));
    }

    [Fact]
    public void Gives_the_member_before_a_new_key_the_comma_it_lacks()
    {
        const string text = """
            {
              "a": 1,
              "b": 2 // two
            }
            """;

        Assert.Equal(
            """
            {
              "a": 1,
              "b": 2, // two
              "c": 3
            }
            """,
            JsonText.Set(text, ["c"], "3"));
    }

    [Fact]
    public void Ends_a_new_last_key_with_a_comma_only_where_the_text_ends_its_last_keys_with_one()
    {
        Assert.Equal("{\n  \"a\": 1,\n  \"b\": 2,\n}\n", JsonText.Set("{\n  \"a\": 1,\n}\n", ["b"], "2"));
        Assert.Equal("{\n  \"a\": 1,\n  \"b\": 2\n}\n", JsonText.Set("{\n  \"a\": 1\n}\n", ["b"], "2"));

        // An object with nothing in it goes by the rest of the text.
        Assert.Equal(
            "{\n  \"a\": {\n    \"c\": 3,\n  },\n  \"b\": 2,\n}\n",
            JsonText.Set("{\n  \"a\": {\n  },\n  \"b\": 2,\n}\n", ["a", "c"], "3"));
        Assert.Equal(
            "{\n  \"a\": {\n    \"c\": 3\n  },\n  \"b\": 2\n}\n",
            JsonText.Set("{\n  \"a\": {\n  },\n  \"b\": 2\n}\n", ["a", "c"], "3"));
    }

    [Fact]
    public void Adds_a_line_below_a_last_member_that_shares_its_line_with_the_closing_brace()
    {
        const string text = """
            { "a": 1,
              "b": 2 }
            """;

        Assert.Equal(
            """
            { "a": 1,
              "b": 2,
              "c": 3 }
            """,
            JsonText.Set(text, ["c"], "3"));
    }

    [Fact]
    public void Puts_a_key_before_the_first_one_that_comes_after_it_in_the_order()
    {
        const string text = """
            {
              "transform": {
                "other": 0,
                "position": [0, 0, 0], // on the floor

                // Twice as big,
                // as the art is small.
                "scale": 2,
              },
            }
            """;

        Assert.Equal(
            """
            {
              "transform": {
                "other": 0,
                "position": [0, 0, 0], // on the floor

                "rotation": [0, 90, 0],
                // Twice as big,
                // as the art is small.
                "scale": 2,
              },
            }
            """,
            JsonText.Set(text, ["transform", "rotation"], "[0, 90, 0]", Order));
    }

    [Fact]
    public void Leaves_a_comment_with_a_blank_line_under_it_where_it_is()
    {
        const string text = """
            {
              // Where it is and how big.

              "scale": 2,
            }
            """;

        Assert.Equal(
            """
            {
              // Where it is and how big.

              "position": 1,
              "scale": 2,
            }
            """,
            JsonText.Set(text, ["position"], "1", Order));
    }

    [Fact]
    public void Puts_a_key_before_one_with_a_comment_in_front_of_it_on_its_line()
    {
        const string text = """
            { // the whole of it
              /* twice */ "scale": 2,
            }
            """;

        Assert.Equal(
            """
            { // the whole of it
              "position": 1,
              /* twice */ "scale": 2,
            }
            """,
            JsonText.Set(text, ["position"], "1", Order));
    }

    [Theory]
    [InlineData("other")]
    [InlineData("scale")]
    public void Puts_a_key_last_when_nothing_there_comes_after_it_in_the_order(string key)
    {
        Assert.Equal($$"""{ "rotation": 1, "position": 2, "{{key}}": 3 }""", JsonText.Set("""{ "rotation": 1, "position": 2 }""", [key], "3", Order));
    }

    [Fact]
    public void Indents_the_first_key_of_an_empty_object_one_step_deeper_than_the_object()
    {
        const string text = """
            {
                "door": {
                },
                "rug": {
                    // Nothing to say about it.
                },
            }
            """;

        string changed = JsonText.Set(JsonText.Set(text, ["door", "model"], "1"), ["rug", "model"], "2");

        Assert.Equal(
            """
            {
                "door": {
                    "model": 1,
                },
                "rug": {
                    // Nothing to say about it.
                    "model": 2,
                },
            }
            """,
            changed);
    }

    [Fact]
    public void Indents_by_two_spaces_when_the_file_shows_no_step_of_its_own()
    {
        Assert.Equal("{\n  \"a\": 1\n}\n", JsonText.Set("{\n}\n", ["a"], "1"));
    }

    [Fact]
    public void Writes_tabs_and_windows_line_ends_when_the_file_has_them()
    {
        const string text = "{\r\n\t\"door\": {\r\n\t},\r\n\t\"rug\": {\r\n\t\t\"scale\": 2\r\n\t}\r\n}\r\n";

        Assert.Equal(
            "{\r\n\t\"door\": {\r\n\t\t\"model\": 1\r\n\t},\r\n\t\"rug\": {\r\n\t\t\"scale\": 2\r\n\t}\r\n}\r\n",
            JsonText.Set(text, ["door", "model"], "1"));
        Assert.Equal(
            "{\r\n\t\"door\": {\r\n\t},\r\n\t\"rug\": {\r\n\t\t\"scale\": 2,\r\n\t\t\"static\": {}\r\n\t}\r\n}\r\n",
            JsonText.Set(text, ["rug", "static"], "{}"));
        Assert.Equal(
            "{\r\n\t\"door\": {\r\n\t},\r\n\t\"rug\": {\r\n\t\t\"position\": 1,\r\n\t\t\"scale\": 2\r\n\t}\r\n}\r\n",
            JsonText.Set(text, ["rug", "position"], "1", Order));
    }

    [Fact]
    public void Makes_the_objects_that_are_missing_on_the_way()
    {
        const string text = """
            {
              "entities": {
                "door": {
                  "model": "models/door.glb",
                },
              },
            }
            """;

        Assert.Equal(
            """
            {
              "entities": {
                "door": {
                  "transform": { "position": [1, 0, 2] },
                  "model": "models/door.glb",
                },
              },
            }
            """,
            JsonText.Set(text, ["entities", "door", "transform", "position"], "[1, 0, 2]", ["transform", "model"]));
        Assert.Equal("""{ "a": { "b": { "c": 1 } } }""", JsonText.Set("{}", ["a", "b", "c"], "1"));
        Assert.Equal("""{"z":0,"a":{"b":{"c":1}}}""", JsonText.Set("""{"z":0}""", ["a", "b", "c"], "1"));
    }

    [Fact]
    public void Writes_a_key_with_any_letters_so_it_is_found_again()
    {
        foreach (string key in new[] { "größe", "日本", "🚪", "say \"hi\"", "back\\slash", "two\nlines", "" })
        {
            string changed = JsonText.Set("""{ "tür": "🚪" }""", [key], "1");

            Assert.Equal("1", JsonText.Get(changed, [key]));
            Assert.Equal("\"🚪\"", JsonText.Get(changed, ["tür"]));
        }

        Assert.Equal("""{ "größe 🚪": 1 }""", JsonText.Set("{}", ["größe 🚪"], "1"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("stone")]
    [InlineData("[1, 2")]
    [InlineData("1 2")]
    [InlineData("1, \"b\": 2")]
    [InlineData("1 // one")]
    [InlineData("/* one */ 1")]
    public void Refuses_what_is_not_one_json_value(string json)
    {
        var problem = Assert.Throws<JsonTextException>(() => JsonText.Set("""{ "a": 1 }""", ["a"], json));

        Assert.Contains("isn't a JSON value. One is written like 4, \"stone\", true, [1, 0, 2] or {}.", problem.Message);
    }

    [Fact]
    public void Refuses_a_text_that_is_not_json_and_a_path_with_no_keys()
    {
        Assert.StartsWith("Line 2 isn't valid JSON:", Assert.Throws<JsonTextException>(() => JsonText.Set("{\n  a: 1 }", ["a"], "1")).Message);
        Assert.Equal(
            "The path to a value needs at least one key, such as entities/door.",
            Assert.Throws<JsonTextException>(() => JsonText.Set("{}", [], "1")).Message);
    }

    [Fact]
    public void Refuses_a_path_through_a_value_that_is_not_an_object()
    {
        const string text = """{ "door": { "transform": [1, 2] } }""";

        Assert.Equal(
            "door/transform is [1, 2], not an object, so position can't be set in it.",
            Assert.Throws<JsonTextException>(() => JsonText.Set(text, ["door", "transform", "position"], "1")).Message);
        Assert.Equal(
            "The file is [], not an object, so door can't be set in it.",
            Assert.Throws<JsonTextException>(() => JsonText.Set("[]", ["door"], "1")).Message);
    }
}
