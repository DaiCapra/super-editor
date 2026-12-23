using SuperEditor.Files;

namespace SuperEditor.Tests.Files;

public class JsonTextGetTests
{
    private const string Door = """
        // The way in.
        {
          "entities": {
            "door": {
              "transform": { "position": [0, 0, 4.5] /* the front */, "scale" : 2 },
              "model": "models/door.glb", // from the shop
              "open": null,
              "static": {},
            },
          },
        }
        """;

    [Theory]
    [InlineData("[0, 0, 4.5]", "entities", "door", "transform", "position")]
    [InlineData("2", "entities", "door", "transform", "scale")]
    [InlineData("""{ "position": [0, 0, 4.5] /* the front */, "scale" : 2 }""", "entities", "door", "transform")]
    [InlineData("\"models/door.glb\"", "entities", "door", "model")]
    [InlineData("null", "entities", "door", "open")]
    [InlineData("{}", "entities", "door", "static")]
    public void Gives_a_value_as_the_text_writes_it(string value, params string[] path)
    {
        Assert.Equal(value, JsonText.Get(Door, path));
    }

    [Theory]
    [InlineData("entities", "window")]
    [InlineData("entities", "door", "transform", "rotation")]
    [InlineData("entities", "door", "model", "name")]
    [InlineData("entities", "door", "transform", "position", "0")]
    public void Gives_nothing_where_there_is_no_value(params string[] path)
    {
        Assert.Null(JsonText.Get(Door, path));
    }

    [Fact]
    public void Gives_the_whole_value_for_a_path_with_no_keys()
    {
        Assert.Equal("""{ "a": 1 }""", JsonText.Get("""/* first */ { "a": 1 } // last""", []));
    }

    [Fact]
    public void Gives_the_last_value_of_a_key_that_is_written_twice()
    {
        Assert.Equal("2", JsonText.Get("""{ "a": { "b": 1, "c": 3 }, "a": { "b": 1, "b": 2 } }""", ["a", "b"]));
        Assert.Null(JsonText.Get("""{ "a": { "b": 1, "c": 3 }, "a": { "b": 1 } }""", ["a", "c"]));
    }

    [Fact]
    public void Finds_values_after_letters_that_take_more_than_one_byte()
    {
        const string text = """{ /* größe 🚪 */ "tür": "日本 🚪", "🚪": { "größe": [1, 2] }, "after": 3 }""";

        Assert.Equal("\"日本 🚪\"", JsonText.Get(text, ["tür"]));
        Assert.Equal("[1, 2]", JsonText.Get(text, ["🚪", "größe"]));
        Assert.Equal("3", JsonText.Get(text, ["after"]));
    }

    [Fact]
    public void Finds_a_key_that_is_written_with_escapes()
    {
        Assert.Equal("1", JsonText.Get("""{ "t\u00fcr \"a\"": 1 }""", ["tür \"a\""]));
    }

    [Fact]
    public void Reads_past_a_key_whose_escapes_spell_no_text()
    {
        Assert.Equal("2", JsonText.Get("""{ "\ud800": 1, "a": 2 }""", ["a"]));
    }

    [Theory]
    [InlineData("", "The text is empty.")]
    [InlineData("  \n", "The text is empty.")]
    [InlineData("{\n  \"a\": 1\n  \"b\": 2\n}", "Line 3 isn't valid JSON:")]
    [InlineData("{ \"a\": 1", "Line 1 isn't valid JSON:")]
    [InlineData("{} {}", "Line 1 isn't valid JSON:")]
    [InlineData("{ /* no end }", "Line 1 isn't valid JSON:")]
    public void Says_which_line_of_a_text_is_not_json(string text, string start)
    {
        var problem = Assert.Throws<JsonTextException>(() => JsonText.Get(text, ["a"]));

        Assert.StartsWith(start, problem.Message);
        Assert.DoesNotContain("LineNumber", problem.Message);
    }
}
