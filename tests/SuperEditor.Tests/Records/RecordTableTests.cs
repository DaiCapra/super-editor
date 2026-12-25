using SuperEditor.Commands;

namespace SuperEditor.Tests.Records;

/// <summary>A list of small objects in the form, which is a table that's edited in its cells.</summary>
public class RecordTableTests
{
    private static readonly string Chests = RecordHost.Schema("""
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
        """);

    private static RecordHost Chest(string loot, ICommandRunner? commands = null) =>
        RecordHost.StartOn("chests/old", $$"""{ "id": "old", "loot": {{loot}} }""", commands, Chests);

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

        // The name has the room that the number and the toggle don't need.
        Assert.True(first.Width > 1.5f * beside.Width);
    }

    [Fact]
    public void Edits_in_the_cells_and_moves_adds_and_removes_rows()
    {
        const string axe = """{ "item": "axe", "count": 2 }""";
        const string torch = """{ "item": "torch" }""";
        using var host = Chest($"[{axe}, {torch}]", new NotingRunner());

        host.Enter("loot[0].count", "40");
        host.Enter("loot[1].item", "bread");
        host.Click("edit:loot[1].always");
        host.Click("reset:loot[0]");
        host.Click("add:loot");
        host.PickFromMenu("move:loot[0]", "Move down");

        Assert.Equal(
        [
            $$"""set chests/old loot [{ "item": "axe", "count": 9 }, {{torch}}]""",
            $$"""set chests/old loot [{{axe}}, { "item": "bread" }]""",
            $$"""set chests/old loot [{{axe}}, { "item": "torch", "always": true }]""",
            $"set chests/old loot [{torch}]",
            $$"""set chests/old loot [{{axe}}, {{torch}}, {}]""",
            $"set chests/old loot [{torch}, {axe}]",
        ], host.Commands.Lines);
    }

    [Fact]
    public void A_right_click_puts_a_cell_back_to_its_default()
    {
        using var host = Chest("""[{ "item": "axe", "count": 2 }]""");
        host.PickFromMenu("field:loot[0].count", "Reset to the default");

        Assert.Contains("""[{ "item": "axe" }]""", host.Text("chests/old"));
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

    [Fact]
    public void A_record_that_a_cell_names_opens_under_its_row()
    {
        using var host = Chest("""[{ "item": "axe" }, { "item": "steel-axe", "count": 2 }]""");
        string chest = host.Text("chests/old");
        string steel = host.Text("steel-axe");
        const string weight = "loot[1].item>steel-axe>weight";

        host.Click("fold:loot[1].item");
        Assert.True(host.Shows("This edits content/items/steel-axe.json. 2 records use it."));
        Assert.False(host.Has("referred:loot[0].item"));
        var row = host.Run.FrameOf("field:loot[1].count");
        var form = host.Run.FrameOf("content/items/steel-axe.json");
        Assert.True(form.Y >= row.Y + row.Height);
        Assert.Equal(host.Run.FrameOf("field:loot[1].item").X, form.X, 1f);
        Assert.True(form.X + form.Width >= row.X + row.Width);

        host.Enter(weight, "4");
        Assert.Equal(steel.Replace("3.2", "4"), host.Text("steel-axe"));
        Assert.Equal(chest, host.Text("chests/old"));
        Assert.Equal("4", host.Value(weight));

        // It opens no other records, as they're one level deeper.
        Assert.False(host.Has("fold:loot[1].item>steel-axe>upgradesTo"));

        host.Undo();
        Assert.Equal(steel, host.Text("steel-axe"));
        host.Click("fold:loot[1].item");
        Assert.False(host.Has("edit:" + weight));
    }

    [Fact]
    public void What_is_wrong_in_a_record_that_is_open_is_said_there_and_under_the_row_once_it_is_closed()
    {
        using var host = Chest("""[{ "item": "axe" }, { "item": "nothing" }]""", new NotingRunner());
        Assert.False(host.Has("fold:loot[1].item"));

        host.Click("fold:loot[0].item");
        host.Enter("loot[0].item>axe>weight", "heavy");
        Assert.True(host.Has("refused:loot[0].item>axe>weight"));
        Assert.False(host.Has("refused:loot[0]"));

        host.Click("fold:loot[0].item");
        Assert.True(host.Has("refused:loot[0]"));
    }

    [Fact]
    public void A_record_stays_open_when_its_row_moves()
    {
        using var host = Chest("""[{ "item": "axe" }, { "item": "torch" }]""");
        host.Click("fold:loot[0].item");
        host.PickFromMenu("move:loot[0]", "Move down");

        Assert.True(host.Has("edit:loot[1].item>axe>weight"));
        Assert.False(host.Has("referred:loot[0].item"));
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
