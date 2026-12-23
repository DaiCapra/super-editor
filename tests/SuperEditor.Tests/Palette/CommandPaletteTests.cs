using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Palette;
using SuperEditor.Tests.Commands;
using static SuperEditor.Tests.RunHelp;

namespace SuperEditor.Tests.Palette;

public class CommandPaletteTests
{
    /// <summary>How many rows show at once.</summary>
    private const int MostRows = 8;

    private static void Type(HeadlessRun<PaletteHost> run, string text)
    {
        run.Input.Type(text);
        run.Ticks(3);
    }

    private static void Press(HeadlessRun<PaletteHost> run, Key key)
    {
        run.Input.Press(key);
        run.Ticks(3);
    }

    /// <summary>What's in the palette's box, as a person sees it.</summary>
    private static string Box(HeadlessRun<PaletteHost> run) => run.Element(CommandPalette.FieldId).Value!;

    private static bool HasKeyboard(HeadlessRun<PaletteHost> run) => run.Element(CommandPalette.FieldId).Focused;

    private static UiElement[] Rows(HeadlessRun<PaletteHost> run) => [.. run.Elements.Where(element => element.Role == UiRole.Option)];

    private static string[] Names(HeadlessRun<PaletteHost> run) => [.. Rows(run).Select(row => row.Label)];

    private static string[] Shown(HeadlessRun<PaletteHost> run) => [.. run.ShownText.Select(shown => shown.Text)];

    /// <summary>Whether the whole of this row is in the part of the list that shows, which is all there is under the box.</summary>
    private static bool InSight(HeadlessRun<PaletteHost> run, string command)
    {
        var row = run.FrameOf(CommandPalette.RowId(command));
        return row.Y >= run.FrameOf(CommandPalette.FieldId).Bottom && row.Bottom <= run.FrameOf(CommandPalette.PanelId).Bottom + 0.1f;
    }

    /// <summary>The commands of the long list that are in sight, by their number.</summary>
    private static int[] InSight(HeadlessRun<PaletteHost> run) =>
        [.. Enumerable.Range(0, PaletteHost.Many.Count).Where(i => InSight(run, PaletteHost.Nth(i)))];

    private static void Wheel(HeadlessRun<PaletteHost> run, float notches)
    {
        run.Input.MoveMouse(Middle(run.FrameOf(CommandPalette.PanelId)));
        run.Ticks(1);
        run.Input.Scroll(notches);
        run.Ticks(3);
    }

    [Fact]
    public void Closed_it_shows_nothing_and_leaves_the_mouse_to_what_is_under_it()
    {
        using var run = PaletteHost.Start();

        Assert.False(Has(run, CommandPalette.PanelId));
        Assert.Equal(["Under", "Elsewhere"], Shown(run));
        Assert.DoesNotContain(run.Elements, element => element.Focused);

        Click(run, PaletteHost.Under);
        Assert.Equal(1, run.Game.Clicks);
    }

    [Fact]
    public void Opens_with_the_keyboard_and_a_row_for_every_command()
    {
        using var run = PaletteHost.StartOpen();

        Assert.True(HasKeyboard(run));
        Assert.Equal("", Box(run));
        Assert.Contains("Type a command", Shown(run));
        Assert.Equal(["scene set", "scene unset", "undo", "redo"], Names(run));
        Assert.Equal([true, false, false, false], Rows(run).Select(row => row.Checked));
        Assert.False(Has(run, CommandPalette.RefusalId));
        Assert.False(Has(run, CommandPalette.EmptyId));

        Type(run, "un");
        Assert.Equal("un", run.Game.State.Query);
    }

    [Fact]
    public void A_row_has_the_name_and_the_arguments_on_one_line_and_what_it_does_under_them()
    {
        var command = new ListedCommand("move", "<entity> <place>", "Moves an entity to a place.");
        using var run = PaletteHost.StartOpen([command]);

        var row = run.FrameOf(CommandPalette.RowId("move"));
        var name = run.ShownText.Single(shown => shown.Text == "move").Frame;
        var arguments = run.ShownText.Single(shown => shown.Text == command.Arguments).Frame;
        var summary = run.ShownText.Single(shown => shown.Text == command.Summary).Frame;
        Assert.True(name.Right <= arguments.X, "The arguments should come after the name.");
        Assert.Equal(Middle(name).Y, Middle(arguments).Y, 1f);
        Assert.True(summary.Y >= name.Bottom, "The summary should be under the name.");
        Assert.Equal(name.X, summary.X);
        Assert.All([name, arguments, summary], text => Assert.True(text.Y >= row.Y && text.Bottom <= row.Bottom && text.Right <= row.Right));
    }

    [Fact]
    public void Cuts_a_row_off_where_it_ends_and_never_the_name_before_the_rest()
    {
        string lots = string.Join(' ', Enumerable.Repeat("<argument>", 30));
        using var run = PaletteHost.StartOpen([new ListedCommand("move", lots, lots), new ListedCommand("stop")]);

        var row = run.FrameOf(CommandPalette.RowId("move"));
        Assert.Equal(row.Height, run.FrameOf(CommandPalette.RowId("stop")).Height);
        Assert.Contains("move", Shown(run));
        var cut = run.ShownText.Where(shown => shown.Text.StartsWith("<argument>")).ToArray();
        Assert.Equal(2, cut.Length);
        Assert.All(cut, text =>
        {
            Assert.EndsWith("…", text.Text);
            Assert.True(text.Frame.Right <= row.Right);
        });
    }

    [Fact]
    public void Lists_only_what_fits_what_is_typed_and_is_no_taller_than_that()
    {
        using var run = PaletteHost.StartOpen();
        var all = run.FrameOf(CommandPalette.PanelId);

        Type(run, "scene");

        Assert.Equal(["scene set", "scene unset"], Names(run));
        Assert.True(Rows(run)[0].Checked);
        var fewer = run.FrameOf(CommandPalette.PanelId);
        float row = run.FrameOf(CommandPalette.RowId("scene set")).Height;
        Assert.Equal(all.Height - 2f * row, fewer.Height, 0.1f);
        Assert.Equal((all.X, all.Y, all.Width), (fewer.X, fewer.Y, fewer.Width));
    }

    [Fact]
    public void Says_so_when_nothing_fits()
    {
        using var run = PaletteHost.StartOpen();

        Type(run, "xyz");

        Assert.Empty(Rows(run));
        Assert.True(Has(run, CommandPalette.EmptyId));
        Assert.Contains("No command matches.", Shown(run));

        Press(run, Key.Enter);
        Assert.Empty(run.Game.Runner.Lines);
        Assert.True(run.Game.State.Open);

        Press(run, Key.Backspace);
        Press(run, Key.Backspace);
        Press(run, Key.Backspace);
        Assert.False(Has(run, CommandPalette.EmptyId));
        Assert.Equal(4, Rows(run).Length);
    }

    [Fact]
    public void Enter_picks_the_highlighted_row_which_the_arrows_move()
    {
        using var run = PaletteHost.StartOpen();

        Press(run, Key.Down);
        Press(run, Key.Down);
        Press(run, Key.Down);
        Press(run, Key.Up);
        Assert.Equal([false, false, true, false], Rows(run).Select(row => row.Checked));
        Assert.True(HasKeyboard(run), "The arrows should leave the keyboard with the box.");

        Press(run, Key.Enter);

        Assert.Equal(["undo"], run.Game.Runner.Lines);
        Assert.False(run.Game.State.Open);
        Assert.False(Has(run, CommandPalette.PanelId));
    }

    [Fact]
    public void A_click_on_a_command_without_arguments_runs_it_and_closes()
    {
        using var run = PaletteHost.StartOpen();

        Click(run, CommandPalette.RowId("redo"));

        Assert.Equal(["redo"], run.Game.Runner.Lines);
        Assert.False(run.Game.State.Open);
        Assert.False(Has(run, CommandPalette.PanelId));
        Assert.Equal(0, run.Game.Clicks);
    }

    [Fact]
    public void A_click_on_a_command_with_arguments_puts_it_in_the_box_and_typing_carries_on_after_it()
    {
        using var run = PaletteHost.StartOpen();

        Click(run, CommandPalette.RowId("scene set"));

        Assert.Empty(run.Game.Runner.Lines);
        Assert.Equal("scene set ", Box(run));
        Assert.True(HasKeyboard(run));

        Type(run, "crypt door light.intensity 2");
        Assert.Equal("scene set crypt door light.intensity 2", Box(run));

        Press(run, Key.Enter);
        Assert.Equal(["scene set crypt door light.intensity 2"], run.Game.Runner.Lines);
        Assert.False(run.Game.State.Open);
    }

    [Fact]
    public void Enter_on_a_command_with_arguments_puts_it_in_the_box_in_place_of_what_was_typed()
    {
        using var run = PaletteHost.StartOpen();
        Type(run, "uns");

        Press(run, Key.Enter);
        Assert.Equal("scene unset ", Box(run));
        Assert.True(HasKeyboard(run));

        Type(run, "crypt");
        Assert.Equal("scene unset crypt", Box(run));
        Assert.Empty(run.Game.Runner.Lines);
    }

    [Fact]
    public void Shows_how_a_command_is_written_while_its_arguments_are_typed()
    {
        var command = PaletteHost.Few[0];
        using var run = PaletteHost.StartOpen(query: "scene set crypt");

        Assert.Empty(Rows(run));
        string[] shown = Shown(run);
        Assert.Contains(command.Usage, shown);
        Assert.Contains(command.Summary, shown);
        Assert.Contains("Such as: " + command.Example, shown);

        // It isn't a row, so a click on it picks nothing, and typing goes on.
        Click(run, CommandPalette.RowId(command.Name));
        Assert.Equal("scene set crypt", Box(run));
        Type(run, " door");
        Assert.Equal("scene set crypt door", Box(run));
        Assert.Empty(run.Game.Runner.Lines);
    }

    [Fact]
    public void Gives_no_example_that_says_the_same_as_the_usage()
    {
        using var run = PaletteHost.StartOpen(query: "undo ");

        Assert.Contains("undo", Shown(run));
        Assert.DoesNotContain(Shown(run), text => text.StartsWith("Such as"));
    }

    [Fact]
    public void Shows_why_a_command_was_refused_until_the_next_letter_and_keeps_the_keyboard()
    {
        string why = string.Join(' ', Enumerable.Repeat("There's no scene called cript in this project.", 5));
        using var run = PaletteHost.StartOpen(runner: NotingRunner.Refusing(why), query: "scene set cript");
        var before = run.FrameOf(CommandPalette.PanelId);

        Press(run, Key.Enter);

        Assert.True(run.Game.State.Open);
        Assert.Equal("scene set cript", Box(run));
        Assert.True(HasKeyboard(run));
        var panel = run.FrameOf(CommandPalette.PanelId);
        var refusal = run.FrameOf(CommandPalette.RefusalId);
        var line = run.ShownText.First(shown => shown.Text.StartsWith("There's no scene")).Frame;
        Assert.Equal(before.Width, panel.Width);
        Assert.True(refusal.Y >= run.FrameOf(CommandPalette.RowId("scene set")).Bottom, "The reason should be under the rest.");
        Assert.True(refusal.Right <= panel.Right && refusal.Bottom <= panel.Bottom + 0.1f, "The reason should fit in the palette.");
        Assert.True(line.Height > 30f, "A long reason should wrap, so that all of it can be read.");

        Type(run, "s");

        Assert.False(Has(run, CommandPalette.RefusalId));
        Assert.Equal("scene set cripts", Box(run));
        Assert.Equal(before, run.FrameOf(CommandPalette.PanelId));
    }

    [Fact]
    public void A_command_refused_after_a_click_leaves_the_box_with_the_keyboard_too()
    {
        using var run = PaletteHost.StartOpen(runner: NotingRunner.Refusing("There's nothing to undo."));

        Click(run, CommandPalette.RowId("undo"));

        Assert.True(Has(run, CommandPalette.RefusalId));
        Assert.True(HasKeyboard(run));
        Type(run, "re");
        Assert.False(Has(run, CommandPalette.RefusalId));
        Assert.Equal("re", Box(run));
    }

    [Fact]
    public void Shows_eight_rows_of_a_long_list_and_moves_them_no_more_than_the_highlight_needs()
    {
        using var run = PaletteHost.StartOpen(PaletteHost.Many);
        int last = PaletteHost.Many.Count - 1;
        Assert.Equal(Enumerable.Range(0, MostRows), InSight(run));

        // Down through what shows, and then a row at a time.
        for (int at = 1; at <= last; at++)
        {
            Press(run, Key.Down);
            Assert.Equal(at, run.Game.State.Highlighted);
            Assert.Equal(Enumerable.Range(Math.Max(at - MostRows + 1, 0), MostRows), InSight(run));
        }

        // Back up nothing moves until the highlight is at the top.
        for (int at = last - 1; at > last - MostRows; at--)
        {
            Press(run, Key.Up);
            Assert.Equal(Enumerable.Range(last - MostRows + 1, MostRows), InSight(run));
        }

        Press(run, Key.Up);
        Assert.Equal(last - MostRows, InSight(run)[0]);
    }

    [Fact]
    public void Goes_round_from_one_end_of_a_long_list_to_the_other()
    {
        using var run = PaletteHost.StartOpen(PaletteHost.Many);
        int last = PaletteHost.Many.Count - 1;

        Press(run, Key.Up);
        Assert.Equal(last, run.Game.State.Highlighted);
        Assert.Equal(Enumerable.Range(last - MostRows + 1, MostRows), InSight(run));

        Press(run, Key.Down);
        Assert.Equal(0, run.Game.State.Highlighted);
        Assert.Equal(Enumerable.Range(0, MostRows), InSight(run));
    }

    [Fact]
    public void Finds_the_highlight_again_after_the_wheel_moved_the_list()
    {
        using var run = PaletteHost.StartOpen(PaletteHost.Many);

        for (int at = 1; at <= 2; at++)
        {
            Wheel(run, -20f);
            Assert.False(InSight(run, PaletteHost.Nth(at)), "The wheel should have moved the list.");

            Press(run, Key.Down);
            Assert.True(InSight(run, PaletteHost.Nth(at)), "A step should bring the highlight back into sight.");
        }
    }

    [Fact]
    public void A_new_search_starts_at_the_top_of_what_it_finds()
    {
        using var run = PaletteHost.StartOpen(PaletteHost.Many);
        Press(run, Key.Up);
        Assert.False(InSight(run, PaletteHost.Nth(0)));

        Type(run, "command");

        Assert.Equal(PaletteHost.Many.Count, run.Game.State.Matches.Count);
        Assert.Equal(0, run.Game.State.Highlighted);
        Assert.Equal(Enumerable.Range(0, MostRows), InSight(run));

        // So does one after the wheel moved the list.
        Wheel(run, -20f);
        Assert.False(InSight(run, PaletteHost.Nth(0)));
        Type(run, " ");
        Assert.True(InSight(run, PaletteHost.Nth(0)));
    }

    [Fact]
    public void A_click_beside_it_closes_it_and_goes_no_further()
    {
        using var run = PaletteHost.StartOpen();

        // The text field at the bottom would take the keyboard from any other click.
        Click(run, PaletteHost.Elsewhere);

        Assert.False(run.Game.State.Open);
        Assert.False(Has(run, CommandPalette.PanelId));
        Assert.False(run.Element(PaletteHost.Elsewhere).Focused);
        Assert.Empty(run.Game.Runner.Lines);
    }

    [Fact]
    public void Is_centred_in_what_it_is_put_in_and_as_wide_as_it_says()
    {
        using var run = PaletteHost.StartOpen();
        float middle = run.ScreenSize.X / 2f;
        var panel = run.FrameOf(CommandPalette.PanelId);
        Assert.Equal(middle, Middle(panel).X, 0.1f);

        // The popup's own edge is no part of the panel, and shows by what a click on it does.
        foreach (float side in new[] { -1f, 1f })
        {
            ClickAt(run, new Vector2(middle + side * (CommandPalette.Width / 2f - 2f), Middle(panel).Y));
            Assert.True(run.Game.State.Open, "Just inside its width is still the palette.");

            ClickAt(run, new Vector2(middle + side * (CommandPalette.Width / 2f + 2f), Middle(panel).Y));
            Assert.False(run.Game.State.Open, "Just outside its width is beside the palette.");

            run.Game.State.Show();
            run.Ticks(10);
        }
    }

    [Fact]
    public void Takes_the_keyboard_from_another_field_and_gives_it_back()
    {
        using var run = PaletteHost.Start();
        Click(run, PaletteHost.Elsewhere);
        Type(run, "ab");

        run.Game.State.Show();
        run.Ticks(3);
        Assert.True(HasKeyboard(run));
        Assert.False(run.Element(PaletteHost.Elsewhere).Focused);
        Type(run, "red");
        Assert.Equal("red", Box(run));
        Assert.Equal("ab", run.Game.Text);

        Press(run, Key.Escape);
        Assert.False(run.Game.State.Open);
        Assert.True(run.Element(PaletteHost.Elsewhere).Focused);
        Type(run, "c");
        Assert.Equal("abc", run.Game.Text);
    }

    [Fact]
    public void Gives_the_keyboard_back_after_a_click_on_a_row_as_well()
    {
        using var run = PaletteHost.Start();
        Click(run, PaletteHost.Elsewhere);
        run.Game.State.Show();
        run.Ticks(10);

        Click(run, CommandPalette.RowId("undo"));

        Assert.False(run.Game.State.Open);
        Assert.True(run.Element(PaletteHost.Elsewhere).Focused);
    }

    [Fact]
    public void Keeps_the_keyboard_after_a_click_on_a_part_of_it_that_does_nothing()
    {
        using var run = PaletteHost.StartOpen(PaletteHost.Many);
        var panel = run.FrameOf(CommandPalette.PanelId);
        Type(run, "co");

        // The popup's edge, the room between the box and the list, and the scroll bar.
        Vector2[] places =
        [
            new(panel.X - 6f, Middle(panel).Y),
            new(Middle(panel).X, run.FrameOf(CommandPalette.FieldId).Bottom + 3f),
            new(panel.Right - 3f, panel.Bottom - 20f),
        ];
        string typed = "co";
        foreach (var place in places)
        {
            ClickAt(run, place);
            Assert.True(run.Game.State.Open);
            Assert.True(HasKeyboard(run));
            Type(run, "m");
            typed += "m";
            Assert.Equal(typed, Box(run));
        }

        Assert.Empty(run.Game.Runner.Lines);
    }

    [Fact]
    public void Opens_with_an_empty_box_after_it_was_closed_with_something_in_it()
    {
        using var run = PaletteHost.StartOpen();
        Type(run, "scene set crypt");
        Press(run, Key.Escape);

        run.Game.State.Toggle();
        run.Ticks(3);

        Assert.Equal("", Box(run));
        Assert.True(HasKeyboard(run));
        Assert.Equal(4, Rows(run).Length);
    }
}
