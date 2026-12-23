using SuperEditor.Files;

namespace SuperEditor.Tests.Files;

/// <summary>Taking a key out with its comments, putting it back, moving it and calling it something else.</summary>
public class JsonTextCutTests
{
    private const string Yard = """
        {
          "gate": 1,

          // The old well.
          // It's dry.
          "well": {
            "depth": 9, // metres
          }, // to be filled in
          "yew": 2
        }
        """;

    [Fact]
    public void Takes_the_comments_above_a_key_along_when_asked_to()
    {
        var (text, cut) = JsonText.Cut(Yard, ["well"], above: true);

        Assert.Equal("{\n  \"gate\": 1,\n\n  \"yew\": 2\n}", text);
        Assert.Equal(Yard, JsonText.PutBack(text, ["well"], JsonText.Get(Yard, ["well"])!, cut, next: "yew"));
    }

    [Fact]
    public void Puts_a_last_key_back_with_the_comma_the_one_before_it_had()
    {
        var (text, cut) = JsonText.Cut(Yard, ["yew"]);

        Assert.Contains("  } // to be filled in\n}", text);
        Assert.Equal(Yard, JsonText.PutBack(text, ["yew"], "2", cut, next: null));
    }

    [Fact]
    public void Puts_a_key_back_when_the_rest_of_the_text_has_changed()
    {
        var (text, cut) = JsonText.Cut(Yard, ["well"], above: true);
        string changed = JsonText.Set(JsonText.Set(text, ["gate"], "[1, 2]"), ["zoo"], "3");

        string? back = JsonText.PutBack(changed, ["well"], JsonText.Get(Yard, ["well"])!, cut, next: "yew");

        Assert.Equal(Yard.Replace("\"gate\": 1", "\"gate\": [1, 2]").Replace("\"yew\": 2", "\"yew\": 2,\n  \"zoo\": 3"), back);
    }

    [Fact]
    public void Puts_nothing_back_where_what_stood_around_it_is_gone()
    {
        string json = JsonText.Get(Yard, ["well"])!;
        var (text, cut) = JsonText.Cut(Yard, ["well"], above: true);

        Assert.Null(JsonText.PutBack(text.Replace("1,\n\n", "1, // new\n"), ["well"], json, cut, next: "yew"));
        Assert.Null(JsonText.PutBack(text, ["well"], json, cut, next: "zoo"));
        Assert.Null(JsonText.PutBack(text, ["well"], json, cut, next: "gate"));
        Assert.Null(JsonText.PutBack(text, ["farm", "well"], json, cut, next: "yew"));
        Assert.Null(JsonText.PutBack(Yard, ["well"], json, cut, next: "yew"));
    }

    [Fact]
    public void Gives_the_comments_written_for_a_key()
    {
        var notes = JsonText.Notes(Yard, ["well"]);

        Assert.Equal(["// The old well.", "// It's dry."], notes.Above);
        Assert.Equal("// to be filled in", notes.Beside);
        Assert.True(JsonText.Notes(Yard, ["gate"]).IsEmpty);
        Assert.Equal("// metres", JsonText.Notes(Yard, ["well", "depth"]).Beside);
    }

    [Fact]
    public void Sets_a_key_with_its_comments_and_indents_it_as_the_place_it_lands_in()
    {
        string moved = JsonText.Set(
            """
            {
                "farm": {
                    "barn": 1,
                    "zoo": 2
                }
            }
            """,
            ["farm", "well"],
            JsonText.Get(Yard, ["well"])!,
            order: ["well", "zoo"],
            JsonText.Notes(Yard, ["well"]));

        Assert.Equal(
            """
            {
                "farm": {
                    "barn": 1,
                    // The old well.
                    // It's dry.
                    "well": {
                      "depth": 9, // metres
                    }, // to be filled in
                    "zoo": 2
                }
            }
            """,
            moved);
    }

    [Fact]
    public void Closes_a_comment_that_would_hide_the_rest_of_the_line()
    {
        Assert.Equal(
            """{ /* by hand */ "a": 1 /* one */, "b": 2 }""",
            JsonText.Set("""{ "b": 2 }""", ["a"], "1", order: ["a", "b"], new JsonNotes(["// by hand"], "// one")));
    }

    [Fact]
    public void Opens_the_object_it_makes_for_a_key_that_needs_lines_of_its_own()
    {
        Assert.Equal(
            """
            {
              "yard": {
                "gate": {
                  // Hung high.
                  "bell": 1, // rings
                },
              },
            }
            """,
            JsonText.Set("{\n  \"yard\": {},\n}", ["yard", "gate", "bell"], "1", notes: new JsonNotes(["// Hung high."], "// rings")));
    }

    [Fact]
    public void Renames_a_key_where_it_stands()
    {
        string renamed = JsonText.Rename(Yard, ["well"], "the \"pit\"");

        Assert.Equal(Yard.Replace("\"well\"", "\"the \\\"pit\\\"\""), renamed);
        Assert.Throws<JsonTextException>(() => JsonText.Rename(Yard, ["pit"], "well"));
        Assert.Throws<JsonTextException>(() => JsonText.Rename(Yard, [], "well"));
    }

    [Theory]
    [InlineData("\"door\"", "\"gate\"")]
    [InlineData("[ \"door\", /* door */ \"lever\",\n  { \"door\": \"d\\u006for\" } ]", "[ \"gate\", /* door */ \"lever\",\n  { \"door\": \"gate\" } ]")]
    [InlineData("[1, null, \"\\ud800\", \"a door\"]", "[1, null, \"\\ud800\", \"a door\"]")]
    public void Changes_the_texts_in_a_value_and_no_key_or_comment(string json, string expected)
    {
        Assert.Equal(expected, JsonText.ChangeTexts(json, text => text == "door" ? "gate" : null));
    }
}
