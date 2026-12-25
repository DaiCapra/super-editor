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

    private const string Letters = """{ /* größe 🚪 */ "tür": "日本 🚪", "🚪": { "größe": [1, 2] }, "after": 3 }""";

    [Theory]
    [InlineData(Door, "[0, 0, 4.5]", "entities", "door", "transform", "position")]
    [InlineData(Door, "2", "entities", "door", "transform", "scale")]
    [InlineData(Door, """{ "position": [0, 0, 4.5] /* the front */, "scale" : 2 }""", "entities", "door", "transform")]
    [InlineData(Door, "\"models/door.glb\"", "entities", "door", "model")]
    [InlineData(Door, "null", "entities", "door", "open")]
    [InlineData(Door, "{}", "entities", "door", "static")]
    // There's no value here.
    [InlineData(Door, null, "entities", "window")]
    [InlineData(Door, null, "entities", "door", "transform", "rotation")]
    [InlineData(Door, null, "entities", "door", "model", "name")]
    [InlineData(Door, null, "entities", "door", "transform", "position", "0")]
    // A path with no keys is the whole value.
    [InlineData("""/* first */ { "a": 1 } // last""", """{ "a": 1 }""")]
    // Of a key that's written twice it's the last.
    [InlineData("""{ "a": { "b": 1, "c": 3 }, "a": { "b": 1, "b": 2 } }""", "2", "a", "b")]
    [InlineData("""{ "a": { "b": 1, "c": 3 }, "a": { "b": 1 } }""", null, "a", "c")]
    // Letters can take more than one byte.
    [InlineData(Letters, "\"日本 🚪\"", "tür")]
    [InlineData(Letters, "[1, 2]", "🚪", "größe")]
    [InlineData(Letters, "3", "after")]
    // A key can be written with escapes, which can also spell no text.
    [InlineData("""{ "t\u00fcr \"a\"": 1 }""", "1", "tür \"a\"")]
    [InlineData("""{ "\ud800": 1, "a": 2 }""", "2", "a")]
    public void Gives_a_value_as_the_text_writes_it_and_nothing_where_there_is_none(string text, string? value, params string[] path)
    {
        Assert.Equal(value, JsonText.Get(text, path));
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
