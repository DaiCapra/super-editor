using SuperEditor.Files;

namespace SuperEditor.Tests.Files;

public class JsonTextRemoveTests
{
    [Fact]
    public void Takes_the_lines_of_a_member_that_has_them_to_itself()
    {
        const string text = """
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

        Assert.Equal(
            """
            {
              // The way in.

              // Under the table.
              "rug": {},
              "table": 1
            }
            """,
            JsonText.Remove(text, ["door"]));
        Assert.Equal(
            """
            {
              // The way in.
              "door": {
                "model": "models/door.glb",
              }, // from the shop

              // Under the table.
              "rug": {}
            }
            """,
            JsonText.Remove(text, ["table"]));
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
    [InlineData("{\n  \"a\": 1,\n  \"b\": 2\n}\n")]
    [InlineData("{\n  \"a\": 1,\n  \"b\": 2,\n}\n")]
    [InlineData("{ \"a\": 1, \"b\": 2 }")]
    [InlineData("{ \"a\": 1, \"b\": 2, }")]
    public void Gives_the_text_back_when_a_last_key_that_was_taken_is_set_again(string text)
    {
        Assert.Equal(text, JsonText.Set(JsonText.Remove(text, ["b"]), ["b"], "2"));
    }

    [Fact]
    public void Leaves_an_object_over_several_lines_open_when_its_only_member_goes()
    {
        const string text = "{\r\n\t\"door\": {\r\n\t\t\"model\": 1,\r\n\t},\r\n}\r\n";

        string without = JsonText.Remove(text, ["door", "model"]);

        Assert.Equal("{\r\n\t\"door\": {\r\n\t},\r\n}\r\n", without);
        Assert.Equal(text, JsonText.Set(without, ["door", "model"], "1"));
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

    [Fact]
    public void Takes_one_of_two_members_that_share_a_line()
    {
        const string text = """
            {
              "a": 1, "b": 2, // both
              "c": 3, "d": 4
            }
            """;

        Assert.Equal(
            """
            {
              "b": 2, // both
              "c": 3, "d": 4
            }
            """,
            JsonText.Remove(text, ["a"]));
        Assert.Equal(
            """
            {
              "a": 1,
              "c": 3
            }
            """,
            JsonText.Remove(JsonText.Remove(text, ["b"]), ["d"]));
    }

    [Fact]
    public void Takes_a_member_that_shares_its_line_with_a_brace()
    {
        const string text = """
            { "a": 1, // one
              "b": 2 }
            """;

        Assert.Equal(
            """
            {
              "b": 2 }
            """,
            JsonText.Remove(text, ["a"]));
        Assert.Equal(
            """
            { "a": 1 // one
             }
            """,
            JsonText.Remove(text, ["b"]));
    }

    [Fact]
    public void Takes_a_key_that_is_written_twice_both_times()
    {
        Assert.Equal("""{ "b": 2 }""", JsonText.Remove("""{ "a": 1, "b": 2, "a": 3 }""", ["a"]));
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
