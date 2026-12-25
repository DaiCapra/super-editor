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

        Assert.Equal(text.Replace("[ 0,0,   4.5 ]", "[1, 0, 2]"), JsonText.Set(text, ["entities", "door", "transform", "position"], "[1, 0, 2]"));
    }

    [Theory]
    [InlineData("{\n  \"a\": [\n    1, // one\n    2,\n  ],\n  \"loop\": true,\n}", "[]", "{\n  \"a\": [],\n  \"loop\": true,\n}")]
    [InlineData("""{ "a": 1, "a": 2 }""", "3", """{ "a": 1, "a": 3 }""")]
    [InlineData("""{ "a": 1 }""", "1", """{ "a": 1 }""")]
    [InlineData("""{"a":[ 1,2 ,3 ]}""", "[ 1,2 ,3 ]", """{"a":[ 1,2 ,3 ]}""")]
    [InlineData("""{ "a": { "b": 1, /* two */ }, }""", """{ "b": 1, /* two */ }""", """{ "a": { "b": 1, /* two */ }, }""")]
    public void Replaces_the_whole_value_and_the_last_of_a_key_that_is_written_twice(string text, string json, string expected)
    {
        Assert.Equal(expected, JsonText.Set(text, ["a"], json));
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

    [Theory]
    // An object stays on one line when one of its values goes over several.
    [InlineData("""
        { "path": [
          1,
        ] }
        """, "loop", "] }", "], \"loop\": 3 }")]
    // A key gets a line of its own, above a comment that was written for nothing.
    [InlineData("""
        {
          "door": {
            "model": "models/door.glb", // from the shop
            // Nothing else yet.
          },
          "rug": {},
        }
        """, "door.static", "// Nothing", "\"static\": 3,\n    // Nothing")]
    // The member before it gets the comma it lacks.
    [InlineData("""
        {
          "a": 1,
          "b": 2 // two
        }
        """, "c", "2 // two", "2, // two\n  \"c\": 3")]
    // The last member can share its line with the closing brace.
    [InlineData("""
        { "a": 1,
          "b": 2 }
        """, "c", "2 }", "2,\n  \"c\": 3 }")]
    // It goes before the first key that comes after it in the order, and before that one's comments.
    [InlineData("""
        {
          "transform": {
            "other": 0,
            "position": [0, 0, 0], // on the floor

            // Twice as big,
            // as the art is small.
            "scale": 2,
          },
        }
        """, "transform.rotation", "// Twice", "\"rotation\": 3,\n    // Twice")]
    // A comment with a blank line under it stays where it is.
    [InlineData("""
        {
          // Where it is and how big.

          "scale": 2,
        }
        """, "position", "\"scale\"", "\"position\": 3,\n  \"scale\"")]
    // The key after it can have a comment in front of it on its line.
    [InlineData("""
        { // the whole of it
          /* twice */ "scale": 2,
        }
        """, "position", "/* twice */", "\"position\": 3,\n  /* twice */")]
    // The first key of an empty object is indented one step of the text's own deeper than the object.
    [InlineData("""
        {
            "door": {
            },
        }
        """, "door.model", "\"door\": {", "\"door\": {\n        \"model\": 3,")]
    [InlineData("""
        {
            "rug": {
                // Nothing to say about it.
            },
        }
        """, "rug.model", "about it.", "about it.\n        \"model\": 3,")]
    public void Adds_a_key_to_an_object_over_several_lines(string text, string path, string was, string now)
    {
        Assert.Equal(text.Replace(was, now), JsonText.Set(text, path.Split('.'), "3", Order));
    }

    [Theory]
    [InlineData("{\n  \"a\": 1,\n}\n", "b", "{\n  \"a\": 1,\n  \"b\": 2,\n}\n")]
    [InlineData("{\n  \"a\": 1\n}\n", "b", "{\n  \"a\": 1,\n  \"b\": 2\n}\n")]
    // An object with nothing in it goes by the rest of the text.
    [InlineData("{\n  \"a\": {\n  },\n  \"b\": 1,\n}\n", "a.c", "{\n  \"a\": {\n    \"c\": 2,\n  },\n  \"b\": 1,\n}\n")]
    [InlineData("{\n  \"a\": {\n  },\n  \"b\": 1\n}\n", "a.c", "{\n  \"a\": {\n    \"c\": 2\n  },\n  \"b\": 1\n}\n")]
    // A text that shows no step of its own gets two spaces.
    [InlineData("{\n}\n", "a", "{\n  \"a\": 2\n}\n")]
    public void Ends_a_new_last_key_with_a_comma_only_where_the_text_ends_its_last_keys_with_one(string text, string path, string expected)
    {
        Assert.Equal(expected, JsonText.Set(text, path.Split('.'), "2"));
    }

    [Theory]
    [InlineData("other")]
    [InlineData("scale")]
    public void Puts_a_key_last_when_nothing_there_comes_after_it_in_the_order(string key)
    {
        Assert.Equal($$"""{ "rotation": 1, "position": 2, "{{key}}": 3 }""", JsonText.Set("""{ "rotation": 1, "position": 2 }""", [key], "3", Order));
    }

    [Theory]
    [InlineData("door.model", "\"door\": {", "\"door\": {\r\n\t\t\"model\": 1")]
    [InlineData("rug.static", "\"scale\": 2", "\"scale\": 2,\r\n\t\t\"static\": 1")]
    [InlineData("rug.position", "\"scale\"", "\"position\": 1,\r\n\t\t\"scale\"")]
    public void Writes_tabs_and_windows_line_ends_when_the_file_has_them(string path, string was, string now)
    {
        const string text = "{\r\n\t\"door\": {\r\n\t},\r\n\t\"rug\": {\r\n\t\t\"scale\": 2\r\n\t}\r\n}\r\n";

        Assert.Equal(text.Replace(was, now), JsonText.Set(text, path.Split('.'), "1", Order));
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
            text.Replace("\"model\"", "\"transform\": { \"position\": [1, 0, 2] },\n      \"model\""),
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

    [Theory]
    [InlineData("{\n  a: 1 }", "a", "Line 2 isn't valid JSON")]
    [InlineData("{}", "", "The path to a value needs at least one key, such as entities/door.")]
    [InlineData("""{ "door": { "transform": [1, 2] } }""", "door.transform.position", "door/transform is [1, 2], not an object, so position can't be set in it.")]
    [InlineData("[]", "door", "The file is [], not an object, so door can't be set in it.")]
    public void Refuses_a_text_that_is_not_json_and_a_path_with_no_keys_or_through_what_is_no_object(string text, string path, string problem)
    {
        string[] keys = path.Split('.', StringSplitOptions.RemoveEmptyEntries);

        // What comes after a colon is the JSON reader's own.
        Assert.Equal(problem, Assert.Throws<JsonTextException>(() => JsonText.Set(text, keys, "1")).Message.Split(':')[0]);
    }
}
