using Super;
using SuperEditor.Play;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Records;

/// <summary>Typing in the table itself: the cells of the selected record.</summary>
public class CatalogCellTests
{
    private const string Refused = "refused:catalog";

    /// <summary>What the field in a cell is called, for what a host does with the fields of a form.</summary>
    private static string Cell(string item, string field) => $"content/items/{item}.json>{field}";

    private static bool HasCell(RecordHost host, string item, string field) => host.Has("edit:" + Cell(item, field));

    private static string[] Picked(RecordHost host) => [.. host.Records.Group.Select(record => record.Id)];

    /// <summary>Clicks an item's row under the title of a column.</summary>
    private static void ClickCell(RecordHost host, string item, string column) =>
        host.ClickAt(new(host.Run.FrameOf("sort:" + column).Middle.X, host.Run.FrameOf($"row:content/items/{item}.json").Middle.Y));

    [Fact]
    public void Enter_in_a_cell_sends_one_command_for_that_record_and_field()
    {
        using var host = RecordHost.Start("items/axe", new NotingRunner());

        host.Enter(Cell("axe", "weight"), "4");

        Assert.Equal(["set items/axe weight 4"], host.Commands.Lines);
    }

    [Fact]
    public void Leaving_a_cell_sends_it_too_and_what_was_there_already_is_no_edit()
    {
        using var host = RecordHost.Start("items/axe", new NotingRunner());

        host.Type(Cell("axe", "weight"), "4");
        ClickCell(host, "bread", "id");
        Assert.Equal(["set items/axe weight 4"], host.Commands.Lines);
        Assert.Equal(["bread"], Picked(host));

        host.Enter(Cell("bread", "weight"), "0.4");
        Assert.Single(host.Commands.Lines);
    }

    [Fact]
    public void F5_plays_with_what_is_still_being_typed()
    {
        using var game = new TempGame();
        using var host = RecordHost.Start("items/axe", play: game.Play);

        host.Type(Cell("axe", "weight"), "4");
        Assert.Contains("\"weight\": 2.5,", host.Text("axe"));
        host.Press(Key.F5);

        Assert.Equal(PlayState.Building, game.Play.State);
        Assert.Contains("\"weight\": 4,", host.Text("axe"));
    }

    [Fact]
    public void Escape_gives_up_what_was_typed_and_the_keys_are_the_tables_again()
    {
        using var host = RecordHost.Start("items/axe", new NotingRunner());

        host.Type(Cell("axe", "weight"), "4");
        host.Press(Key.Escape);
        Assert.Equal("2.5", host.Value(Cell("axe", "weight")));
        host.Press(Key.Down);

        Assert.Equal(["bread"], Picked(host));
        Assert.Empty(host.Commands.Lines);
    }

    [Fact]
    public void An_edit_shows_in_the_form_too_and_one_undo_takes_it_back()
    {
        using var host = RecordHost.Start("items/axe");
        var before = host.Project.Files();

        host.Enter(Cell("axe", "weight"), "4");
        Assert.Contains("\"weight\": 4,", host.Text("axe"));
        Assert.Equal("4", host.Value("weight"));

        host.Undo();
        Assert.Equal(before, host.Project.Files());
        Assert.Equal("2.5", host.Value(Cell("axe", "weight")));
    }

    [Fact]
    public void A_refused_edit_says_why_under_the_table()
    {
        using var host = RecordHost.Start("items/axe", NotingRunner.Refusing("Someone else has the file."));
        Assert.False(host.Has(Refused));

        host.Enter(Cell("axe", "weight"), "4");
        Assert.True(host.Has(Refused));
        Assert.True(host.Shows("Someone else has the file."));

        host.Enter(Cell("axe", "weight"), "heavy");
        Assert.True(host.Shows("heavy isn't a number."));
        Assert.Single(host.Commands.Lines);

        ClickCell(host, "bread", "id");
        Assert.False(host.Has(Refused));
    }

    [Fact]
    public void Only_a_value_on_one_line_that_the_record_can_have_is_edited_in_its_cell()
    {
        using var host = RecordHost.Start("items/axe", new NotingRunner());
        Assert.All(["name", "kind", "model", "chopPower", "weight", "stackable", "upgradesTo"], field => Assert.True(HasCell(host, "axe", field), field));

        // A vector and a list take more room, and the axe has no healing to set an amount in.
        Assert.All(["heldAt", "tags", "healing.amount"], field => Assert.False(HasCell(host, "axe", field), field));

        // Bread chops nothing, but it heals.
        host.Reveal("items/bread");
        Assert.False(HasCell(host, "bread", "chopPower"));
        Assert.True(HasCell(host, "bread", "healing.amount"));
        Assert.False(HasCell(host, "axe", "weight"));
    }

    [Fact]
    public void A_choice_and_a_toggle_are_set_at_once()
    {
        using var host = RecordHost.StartOn("traps/a", """{ "id": "a", "kind": "dart" }""", new NotingRunner(),
            RecordHost.Schema(""" "kind": { "enum": ["dart", "pit"] }, "armed": { "type": "boolean", "default": false } """));

        host.Pick("content/traps/a.json>kind", "pit");
        host.Click("edit:content/traps/a.json>armed");

        Assert.Equal(["set traps/a kind \"pit\"", "set traps/a armed true"], host.Commands.Lines);
    }

    [Fact]
    public void A_first_click_only_selects_the_row_and_several_that_are_selected_have_no_fields()
    {
        using var host = RecordHost.Start("items/axe", new NotingRunner());

        ClickCell(host, "bread", "weight");
        Assert.True(HasCell(host, "bread", "weight"));
        host.Press(Key.Down);
        Assert.Equal(["crypt-key"], Picked(host));

        host.Run.Input.Hold(Key.LeftControl);
        ClickCell(host, "axe", "weight");
        Assert.Equal(["axe", "crypt-key"], Picked(host));
        Assert.False(HasCell(host, "axe", "weight"));

        // The one that's left alone has them, and Ctrl on one still takes its row out.
        ClickCell(host, "crypt-key", "weight");
        Assert.True(HasCell(host, "axe", "weight"));
        ClickCell(host, "axe", "weight");
        Assert.Empty(Picked(host));
    }

    [Fact]
    public void Tab_goes_on_to_the_next_cell_while_the_row_moves_to_its_new_place()
    {
        using var host = RecordHost.Start("items/axe");
        host.Click("sort:chopPower");

        host.Type(Cell("axe", "chopPower"), "9");
        host.Press(Key.Tab);
        host.Enter("6");

        Assert.Equal("axe", host.Ids("catalog")[^1]);
        Assert.Contains("\"chopPower\": 9,", host.Text("axe"));
        Assert.Contains("\"weight\": 6,", host.Text("axe"));
    }

    [Fact]
    public void What_was_typed_in_a_row_that_was_scrolled_away_is_sent_when_another_is_clicked_and_the_keys_work_again()
    {
        using var host = RecordHost.Start("items/axe", before: project =>
        {
            for (int i = 0; i < 300; i++)
            {
                project.WriteFile($"content/items/item-{i}.json", $$"""{ "id": "item-{{i}}", "name": "Item", "kind": "key", "model": "props/log.glb" }""");
            }
        });
        host.Type(Cell("axe", "weight"), "4");
        host.Run.Wheel(host.Run.FrameOf("catalog").Middle, -500f);
        Assert.False(HasCell(host, "axe", "weight"));

        ClickCell(host, "torch", "id");
        Assert.Contains("\"weight\": 4,", host.Text("axe"));
        host.Press(Key.Up);
        Assert.NotEqual(["torch"], Picked(host));
    }
}
