using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Commands;

namespace SuperEditor.Tests.Records;

/// <summary>A list of small objects in the form, which is a table that's edited in its cells.</summary>
public class RecordTableTests
{
    private const string Chests = """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "loot": {
              "type": "array", "default": [], "minItems": 0,
              "items": {
                "type": "object",
                "properties": {
                  "item": { "type": "string", "x-super": { "kind": "ref", "to": ["items"] } },
                  "count": { "type": "integer", "default": 1, "minimum": 1, "maximum": 9, "x-super": { "unit": "pcs", "showIf": { "field": "always", "is": [false] } } },
                  "always": { "type": "boolean", "default": false }
                },
                "required": ["item"]
              }
            }
          },
          "required": ["id"]
        }
        """;

    private static RecordHost Chest(string loot, ICommandRunner? commands = null) => RecordHost.Start("chests/old", commands, project =>
    {
        string content = Path.Combine(project.Root, "content");
        TempFolder.Write(Path.Combine(content, "chests", "old.json"), $$"""{ "id": "old", "loot": {{loot}} }""");
        TempFolder.Write(Path.Combine(content, ".schemas", "chests.schema.json"), Chests);
    });

    private static string Text(RecordHost host) => File.ReadAllText(Path.Combine(host.Project.Root, "content", "chests", "old.json"));

    [Fact]
    public void Small_objects_are_rows_with_one_heading_for_each_field()
    {
        using var host = Chest("""[{ "item": "axe", "count": 2 }, { "item": "torch" }]""", new NotingRunner());

        Assert.Single(host.Run.ShownText, shown => shown.Text == "Item");
        Assert.Single(host.Run.ShownText, shown => shown.Text == "Count (pcs)");
        Assert.False(host.Has("slide:loot[0].count"));
        var first = host.Run.FrameOf("field:loot[0].item");
        var beside = host.Run.FrameOf("field:loot[0].count");
        var below = host.Run.FrameOf("field:loot[1].item");
        Assert.Equal(first.Y, beside.Y);
        Assert.True(beside.X >= first.X + first.Width);
        Assert.Equal(first.X, below.X);
        Assert.True(below.Y > first.Y);

        var heading = host.Run.ShownText.Single(shown => shown.Text == "Count (pcs)").Frame;
        Assert.Equal(beside.X, heading.X, 1f);
    }

    [Fact]
    public void Edits_in_the_cells_and_moves_adds_and_removes_rows()
    {
        const string axe = """{ "item": "axe", "count": 2 }""";
        const string torch = """{ "item": "torch" }""";
        var commands = new NotingRunner();
        using var host = Chest($"[{axe}, {torch}]", commands);

        host.Enter("loot[0].count", "40");
        host.Enter("loot[1].item", "bread");
        host.Click("edit:loot[1].always");
        host.Click("reset:loot[0]");
        host.Click("add:loot");
        RunHelp.ClickAt(host.Run, RunHelp.Middle(host.Run.FrameOf("move:loot[0]")), MouseButton.Right);
        RunHelp.ClickAt(host.Run, RunHelp.Middle(host.Run.Elements.Single(element => element.Role == UiRole.MenuItem && element.Label == "Move down").Frame));

        Assert.Equal(
        [
            $$"""set chests/old loot [{ "item": "axe", "count": 9 }, {{torch}}]""",
            $$"""set chests/old loot [{{axe}}, { "item": "bread" }]""",
            $$"""set chests/old loot [{{axe}}, { "item": "torch", "always": true }]""",
            $"set chests/old loot [{torch}]",
            $$"""set chests/old loot [{{axe}}, {{torch}}, {}]""",
            $"set chests/old loot [{torch}, {axe}]",
        ], commands.Lines);
    }

    [Fact]
    public void A_right_click_puts_a_cell_back_to_its_default()
    {
        using var host = Chest("""[{ "item": "axe", "count": 2 }]""");
        RunHelp.ClickAt(host.Run, RunHelp.Middle(host.Run.FrameOf("field:loot[0].count")), MouseButton.Right);
        RunHelp.ClickAt(host.Run, RunHelp.Middle(host.Run.Elements.Single(element => element.Role == UiRole.MenuItem && element.Label == "Reset to the default").Frame));

        Assert.Contains("""[{ "item": "axe" }]""", Text(host));
        Assert.Equal("1", host.Value("loot[0].count"));
    }

    [Fact]
    public void What_is_wrong_in_a_row_is_said_under_it()
    {
        using var host = Chest("""[{ "item": "axe" }, { "count": 3 }]""", new NotingRunner());
        Assert.False(host.Has("refused:loot[0]"));
        Assert.True(host.Shows("Item has no default, so it has to be set."));

        host.Enter("loot[0].count", "many");
        Assert.True(host.Shows("many isn't a number."));
        Assert.True(host.Has("refused:loot[0]"));
    }

    [Fact]
    public void A_value_that_does_not_apply_in_its_row_shows_only_when_the_file_has_it()
    {
        using var host = Chest("""[{ "item": "axe", "always": true, "count": 7 }, { "item": "torch", "always": true }]""", new NotingRunner());
        Assert.False(host.Has("edit:loot[0].count"));
        Assert.True(host.Shows("7"));
        Assert.False(host.Has("edit:loot[1].count"));
    }

    [Theory]
    [InlineData("""[{ "item": "axe", "note": "by hand" }]""")]
    [InlineData("""[{ "item": "axe" }, 4]""")]
    public void Something_that_no_column_is_for_keeps_the_items_as_forms(string loot)
    {
        using var host = Chest(loot, new NotingRunner());
        Assert.True(host.Has("slide:loot[0].count"));
    }
}
