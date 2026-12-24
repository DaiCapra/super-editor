using System.Text.Json;
using System.Text.Json.Nodes;
using SuperEditor.Files;

namespace SuperEditor.Tests.Files;

public class JsonListTextTests
{
    private const string Effects = """
        [
            // Warm.
            { "kind": "glow", "power": 2 }, // Not too bright.
            {
              "kind": "smoke",
              // Thin.
              "power": 1
            },
            { "kind": "spark" } // Now and then.
          ]
        """;

    [Theory]
    [InlineData("""[{"kind":"glow","power":2},{"kind":"smoke","power":3},{"kind":"spark"}]""", "\"power\": 1", "\"power\": 3")]
    [InlineData("""[{"kind":"glow","power":2},{"kind":"smoke","power":1},{"kind":"ash"}]""", "{ \"kind\": \"spark\" }", "{\"kind\":\"ash\"}")]
    [InlineData("""[{"kind":"smoke","power":1},{"kind":"spark"}]""", "    { \"kind\": \"glow\", \"power\": 2 }, // Not too bright.\n", "")]
    [InlineData("""[{"kind":"glow","power":2},7,{"kind":"smoke","power":1},{"kind":"spark"}]""", "bright.\n", "bright.\n    7,\n")]
    [InlineData("""[{"kind":"glow","power":2},{"kind":"smoke","power":1},{"kind":"spark"},7]""", "{ \"kind\": \"spark\" } // Now and then.\n", "{ \"kind\": \"spark\" }, // Now and then.\n    7\n")]
    public void Changes_only_the_lines_of_the_items_that_change(string to, string was, string now)
    {
        string effects = Effects.ReplaceLineEndings("\n");
        Assert.Contains(was, effects);

        Assert.Equal(effects.Replace(was, now), JsonListText.Change(effects, to));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 0)]
    [InlineData(1, 0)]
    [InlineData(1, 2)]
    public void Moves_an_item_with_its_comments(int from, int to)
    {
        string[] items =
        [
            "    // Warm.\n    { \"kind\": \"glow\", \"power\": 2 }, // Not too bright.\n",
            "    {\n      \"kind\": \"smoke\",\n      // Thin.\n      \"power\": 1\n    },\n",
            "    { \"kind\": \"spark\" }, // Now and then.\n",
        ];
        string[] values = ["""{"kind":"glow","power":2}""", """{"kind":"smoke","power":1}""", """{"kind":"spark"}"""];

        Assert.Equal(List(Moved(items)), JsonListText.Change(List(items), $"[{string.Join(", ", Moved(values))}]"));

        static string List(string[] items) => $"[\n{string.Concat(items)}  ]";

        string[] Moved(string[] all)
        {
            var moved = all.ToList();
            moved.RemoveAt(from);
            moved.Insert(to, all[from]);
            return [.. moved];
        }
    }

    [Theory]
    [InlineData("[1, 2]", "[1, 3]")]
    [InlineData("[\n1\n]", "null")]
    [InlineData("{\n}", "[1]")]
    public void Writes_anything_but_a_list_over_several_lines_again(string was, string json) => Assert.Equal(json, JsonListText.Change(was, json));

    [Fact]
    public void Makes_any_list_out_of_any_other()
    {
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        string[] values = ["1", "\"a, b\"", "[2, 3]", "{ \"x\": 1 }", "{ \"x\": 2, \"y\": [] }", "[\n    4, // Four.\n    5\n  ]", "{\n    // Ex.\n    \"x\": 3\n  }", "null"];
        string[] gaps = [" ", "\n  ", " // One.\n  ", "\n  /* Two. */ ", "\n\n  // Three.\n  "];
        for (int seed = 0; seed < 3000; seed++)
        {
            var random = new Random(seed);
            string[] Some() => [.. Enumerable.Range(0, random.Next(6)).Select(_ => values[random.Next(values.Length)])];
            string Gap() => gaps[random.Next(gaps.Length)];

            var items = Some();
            string text = "[" + Gap() + string.Concat(items.Select((item, i) => item + (i < items.Length - 1 || random.Next(2) == 0 ? "," : "") + Gap())) + "\n]";
            var next = Some();
            if (items.Length > 1 && random.Next(3) == 0)
            {
                // The same items with one of them in another place.
                var moved = items.ToList();
                string item = moved[random.Next(moved.Count)];
                moved.Remove(item);
                moved.Insert(random.Next(moved.Count + 1), item);
                next = [.. moved];
            }

            string to = JsonSerializer.Serialize(JsonNode.Parse($"[{string.Join(",\n", next)}]", null, options));

            string changed = JsonListText.Change(text, to);

            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(to), JsonNode.Parse(changed, null, options)), $"Seed {seed}:\n{text}\n\nto {to} became\n\n{changed}");
        }
    }
}
