using SuperEditor.Files;

namespace SuperEditor.Tests.Files;

public class JsonTextRemoveTests
{
    private const string Room = """
        {
          // The way in.
          "door": {
            "model": "models/door.glb",
          }, // from the shop

          // Under the table.
          "rug": {},
          "table": 1
        }
        """;

    private const string Shared = """
        {
          "a": 1, "b": 2, // both
          "c": 3, "d": 4
        }
        """;

    private const string Braces = """
        { "a": 1, // one
          "b": 2 }
        """;

    [Theory]
    // A member that has its lines to itself goes with them.
    [InlineData(Room, "door", "  \"door\": {\n    \"model\": \"models/door.glb\",\n  }, // from the shop\n", "")]
    [InlineData(Room, "table", "{},\n  \"table\": 1", "{}")]
    // One that shares its line leaves the others on it.
    [InlineData(Shared, "a", "\"a\": 1, ", "")]
    [InlineData(Shared, "b", " \"b\": 2, // both", "")]
    [InlineData(Shared, "d", ", \"d\": 4", "")]
    // It can share it with a brace.
    [InlineData(Braces, "a", " \"a\": 1, // one", "")]
    [InlineData(Braces, "b", "1, // one\n  \"b\": 2 }", "1 // one\n }")]
    // A key that's written twice goes both times.
    [InlineData("""{ "a": 1, "b": 2, "a": 3 }""", "a", """{ "a": 1, "b": 2, "a": 3 }""", """{ "b": 2 }""")]
    public void Takes_a_member_and_what_is_its_own(string text, string key, string was, string now)
    {
        Assert.Contains(was, text);
        Assert.Equal(text.Replace(was, now), JsonText.Remove(text, [key]));
    }

    [Theory]
    [InlineData("{\n  \"a\": 1\n}\n")]
    [InlineData("{\n  \"a\": 1,\n}\n")]
    [InlineData("{\n  \"a\": 1 // one\n}\n")]
    [InlineData("{\r\n\t\"a\": {\r\n\t\t\"c\": 1\r\n\t}\r\n}\r\n")]
    [InlineData("{ \"a\": 1 }")]
    [InlineData("{ \"a\": 1, }")]
    [InlineData("{\"a\":1}")]
    public void Gives_the_text_back_when_a_key_that_was_added_last_is_taken_again(string text)
    {
        string added = JsonText.Set(text, ["b"], "2");

        Assert.Equal("2", JsonText.Get(added, ["b"]));
        Assert.Equal(text, JsonText.Remove(added, ["b"]));
    }

    [Theory]
    [InlineData("{\n  \"a\": 1,\n  \"b\": 2\n}\n", "b", "{\n  \"a\": 1\n}\n")]
    [InlineData("{\n  \"a\": 1,\n  \"b\": 2,\n}\n", "b", "{\n  \"a\": 1,\n}\n")]
    [InlineData("{ \"a\": 1, \"b\": 2 }", "b", "{ \"a\": 1 }")]
    [InlineData("{ \"a\": 1, \"b\": 2, }", "b", "{ \"a\": 1, }")]
    // An object over several lines stays open when its only member goes.
    [InlineData("{\r\n\t\"a\": {\r\n\t\t\"b\": 2,\r\n\t},\r\n}\r\n", "a.b", "{\r\n\t\"a\": {\r\n\t},\r\n}\r\n")]
    public void Gives_the_text_back_when_a_last_key_that_was_taken_is_set_again(string text, string path, string without)
    {
        Assert.Equal(without, JsonText.Remove(text, path.Split('.')));
        Assert.Equal(text, JsonText.Set(without, path.Split('.'), "2"));
    }

    [Theory]
    [InlineData("""{ "a": 1, "b": 2 }""", """{ "b": 2 }""", """{ "a": 1 }""")]
    [InlineData("""{ "a": 1, "b": 2, }""", """{ "b": 2, }""", """{ "a": 1, }""")]
    [InlineData("""{"a":1,"b":2}""", """{"b":2}""", """{"a":1}""")]
    [InlineData("""{ "a": 1 /* one */, "b": 2 /* two */ }""", """{ "b": 2 /* two */ }""", """{ "a": 1 /* one */ }""")]
    [InlineData("""{ "a": 1, /* two */ "b": 2 }""", """{ /* two */ "b": 2 }""", """{ "a": 1 }""")]
    public void Leaves_an_object_on_one_line_tidy(string text, string withoutA, string withoutB)
    {
        Assert.Equal(withoutA, JsonText.Remove(text, ["a"]));
        Assert.Equal(withoutB, JsonText.Remove(text, ["b"]));
        Assert.Equal("{}", JsonText.Remove(withoutA, ["b"]));
        Assert.Equal("{}", JsonText.Remove(withoutB, ["a"]));
    }

    [Theory]
    [InlineData("b")]
    [InlineData("b", "c")]
    [InlineData("a", "b")]
    [InlineData("list", "0")]
    public void Leaves_a_text_without_the_key_as_it_was(params string[] path)
    {
        const string text = """{ "a": 1,   "list": [ 1 ] }""";

        Assert.Equal(text, JsonText.Remove(text, path));
    }

    [Fact]
    public void Refuses_a_text_that_is_not_json_and_a_path_with_no_keys()
    {
        Assert.Throws<JsonTextException>(() => JsonText.Remove("{ a }", ["a"]));
        Assert.Throws<JsonTextException>(() => JsonText.Remove("{}", []));
    }
}
