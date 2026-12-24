using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Palette;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Palette;

public sealed class CommandPaletteTests : IDisposable
{
    /// <summary>How many rows show at once.</summary>
    private const int MostRows = 8;

    private readonly HeadlessRun<PaletteHost> _run = PaletteHost.StartOpen();

    public void Dispose() => _run.Dispose();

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

    /// <summary>Moves the long list a good way down with the wheel.</summary>
    private static void WheelDown(HeadlessRun<PaletteHost> run) => run.Wheel(run.FrameOf(CommandPalette.PanelId).Middle, -20f);

    [Fact]
    public void Closed_it_shows_nothing_and_leaves_the_mouse_to_what_is_under_it()
    {
        using var run = PaletteHost.Start();

        Assert.False(run.Has(CommandPalette.PanelId));
        Assert.Equal(["Under", "Elsewhere"], Shown(run));
        Assert.DoesNotContain(run.Elements, element => element.Focused);

        run.Click(PaletteHost.Under);
        Assert.Equal(1, run.Game.Clicks);
    }

    [Fact]
    public void Opens_with_the_keyboard_and_a_row_for_every_command()
    {
        Assert.True(HasKeyboard(_run));
        Assert.Equal("", Box(_run));
        Assert.Contains("Type a command", Shown(_run));
        Assert.Equal(["scene set", "scene unset", "undo", "redo"], Names(_run));
        Assert.Equal([true, false, false, false], Rows(_run).Select(row => row.Checked));
        Assert.False(_run.Has(CommandPalette.RefusalId));
        Assert.False(_run.Has(CommandPalette.EmptyId));

        _run.Type("un");
        Assert.Equal("un", _run.Game.State.Query);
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
        Assert.Equal(name.Middle.Y, arguments.Middle.Y, 1f);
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
        var all = _run.FrameOf(CommandPalette.PanelId);

        _run.Type("scene");

        Assert.Equal(["scene set", "scene unset"], Names(_run));
        Assert.True(Rows(_run)[0].Checked);
        var fewer = _run.FrameOf(CommandPalette.PanelId);
        float row = _run.FrameOf(CommandPalette.RowId("scene set")).Height;
        Assert.Equal(all.Height - 2f * row, fewer.Height, 0.1f);
        Assert.Equal((all.X, all.Y, all.Width), (fewer.X, fewer.Y, fewer.Width));
    }

    [Fact]
    public void Says_so_when_nothing_fits()
    {
        _run.Type("xyz");

        Assert.Empty(Rows(_run));
        Assert.True(_run.Has(CommandPalette.EmptyId));
        Assert.Contains("No command matches.", Shown(_run));

        _run.Press(Key.Enter);
        Assert.Empty(_run.Game.Runner.Lines);
        Assert.True(_run.Game.State.Open);

        _run.Press(Key.Backspace, Key.Backspace, Key.Backspace);
        Assert.False(_run.Has(CommandPalette.EmptyId));
        Assert.Equal(4, Rows(_run).Length);
    }

    [Fact]
    public void Enter_picks_the_highlighted_row_which_the_arrows_move()
    {
        _run.Press(Key.Down, Key.Down, Key.Down, Key.Up);
        Assert.Equal([false, false, true, false], Rows(_run).Select(row => row.Checked));
        Assert.True(HasKeyboard(_run), "The arrows should leave the keyboard with the box.");

        _run.Press(Key.Enter);

        Assert.Equal(["undo"], _run.Game.Runner.Lines);
        Assert.False(_run.Game.State.Open);
        Assert.False(_run.Has(CommandPalette.PanelId));
    }

    [Fact]
    public void A_click_on_a_command_without_arguments_runs_it_and_closes()
    {
        _run.Click(CommandPalette.RowId("redo"));

        Assert.Equal(["redo"], _run.Game.Runner.Lines);
        Assert.False(_run.Game.State.Open);
        Assert.False(_run.Has(CommandPalette.PanelId));
        Assert.Equal(0, _run.Game.Clicks);
    }

    [Fact]
    public void A_click_on_a_command_with_arguments_puts_it_in_the_box_and_typing_carries_on_after_it()
    {
        _run.Click(CommandPalette.RowId("scene set"));

        Assert.Empty(_run.Game.Runner.Lines);
        Assert.Equal("scene set ", Box(_run));
        Assert.True(HasKeyboard(_run));

        _run.Type("crypt door light.intensity 2");
        Assert.Equal("scene set crypt door light.intensity 2", Box(_run));

        _run.Press(Key.Enter);
        Assert.Equal(["scene set crypt door light.intensity 2"], _run.Game.Runner.Lines);
        Assert.False(_run.Game.State.Open);
    }

    [Fact]
    public void Enter_on_a_command_with_arguments_puts_it_in_the_box_in_place_of_what_was_typed()
    {
        _run.Type("uns");

        _run.Press(Key.Enter);
        Assert.Equal("scene unset ", Box(_run));
        Assert.True(HasKeyboard(_run));

        _run.Type("crypt");
        Assert.Equal("scene unset crypt", Box(_run));
        Assert.Empty(_run.Game.Runner.Lines);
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
        run.Click(CommandPalette.RowId(command.Name));
        Assert.Equal("scene set crypt", Box(run));
        run.Type(" door");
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

        run.Press(Key.Enter);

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

        run.Type("s");

        Assert.False(run.Has(CommandPalette.RefusalId));
        Assert.Equal("scene set cripts", Box(run));
        Assert.Equal(before, run.FrameOf(CommandPalette.PanelId));
    }

    [Fact]
    public void A_command_refused_after_a_click_leaves_the_box_with_the_keyboard_too()
    {
        using var run = PaletteHost.StartOpen(runner: NotingRunner.Refusing("There's nothing to undo."));

        run.Click(CommandPalette.RowId("undo"));

        Assert.True(run.Has(CommandPalette.RefusalId));
        Assert.True(HasKeyboard(run));
        run.Type("re");
        Assert.False(run.Has(CommandPalette.RefusalId));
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
            run.Press(Key.Down);
            Assert.Equal(at, run.Game.State.Highlighted);
            Assert.Equal(Enumerable.Range(Math.Max(at - MostRows + 1, 0), MostRows), InSight(run));
        }

        // Back up nothing moves until the highlight is at the top.
        for (int at = last - 1; at > last - MostRows; at--)
        {
            run.Press(Key.Up);
            Assert.Equal(Enumerable.Range(last - MostRows + 1, MostRows), InSight(run));
        }

        run.Press(Key.Up);
        Assert.Equal(last - MostRows, InSight(run)[0]);
    }

    [Fact]
    public void Goes_round_from_one_end_of_a_long_list_to_the_other()
    {
        using var run = PaletteHost.StartOpen(PaletteHost.Many);
        int last = PaletteHost.Many.Count - 1;

        run.Press(Key.Up);
        Assert.Equal(last, run.Game.State.Highlighted);
        Assert.Equal(Enumerable.Range(last - MostRows + 1, MostRows), InSight(run));

        run.Press(Key.Down);
        Assert.Equal(0, run.Game.State.Highlighted);
        Assert.Equal(Enumerable.Range(0, MostRows), InSight(run));
    }

    [Fact]
    public void Finds_the_highlight_again_after_the_wheel_moved_the_list()
    {
        using var run = PaletteHost.StartOpen(PaletteHost.Many);

        for (int at = 1; at <= 2; at++)
        {
            WheelDown(run);
            Assert.False(InSight(run, PaletteHost.Nth(at)), "The wheel should have moved the list.");

            run.Press(Key.Down);
            Assert.True(InSight(run, PaletteHost.Nth(at)), "A step should bring the highlight back into sight.");
        }
    }

    [Fact]
    public void A_new_search_starts_at_the_top_of_what_it_finds()
    {
        using var run = PaletteHost.StartOpen(PaletteHost.Many);
        run.Press(Key.Up);
        Assert.False(InSight(run, PaletteHost.Nth(0)));

        run.Type("command");

        Assert.Equal(PaletteHost.Many.Count, run.Game.State.Matches.Count);
        Assert.Equal(0, run.Game.State.Highlighted);
        Assert.Equal(Enumerable.Range(0, MostRows), InSight(run));

        // So does one after the wheel moved the list.
        WheelDown(run);
        Assert.False(InSight(run, PaletteHost.Nth(0)));
        run.Type(" ");
        Assert.True(InSight(run, PaletteHost.Nth(0)));
    }

    [Fact]
    public void A_click_beside_it_closes_it_and_goes_no_further()
    {
        // The text field at the bottom would take the keyboard from any other click.
        _run.Click(PaletteHost.Elsewhere);

        Assert.False(_run.Game.State.Open);
        Assert.False(_run.Has(CommandPalette.PanelId));
        Assert.False(_run.Element(PaletteHost.Elsewhere).Focused);
        Assert.Empty(_run.Game.Runner.Lines);
    }

    [Fact]
    public void Is_centred_in_what_it_is_put_in_and_as_wide_as_it_says()
    {
        float middle = _run.ScreenSize.X / 2f;
        var panel = _run.FrameOf(CommandPalette.PanelId);
        Assert.Equal(middle, panel.Middle.X, 0.1f);

        // The popup's own edge is no part of the panel, and shows by what a click on it does.
        foreach (float side in new[] { -1f, 1f })
        {
            _run.ClickAt(new Vector2(middle + side * (CommandPalette.Width / 2f - 2f), panel.Middle.Y));
            Assert.True(_run.Game.State.Open, "Just inside its width is still the palette.");

            _run.ClickAt(new Vector2(middle + side * (CommandPalette.Width / 2f + 2f), panel.Middle.Y));
            Assert.False(_run.Game.State.Open, "Just outside its width is beside the palette.");

            _run.Game.State.Show();
            _run.Ticks(10);
        }
    }

    [Fact]
    public void Takes_the_keyboard_from_another_field_and_gives_it_back()
    {
        using var run = PaletteHost.Start();
        run.Click(PaletteHost.Elsewhere);
        run.Type("ab");

        run.Game.State.Show();
        run.Ticks(3);
        Assert.True(HasKeyboard(run));
        Assert.False(run.Element(PaletteHost.Elsewhere).Focused);
        run.Type("red");
        Assert.Equal("red", Box(run));
        Assert.Equal("ab", run.Game.Text);

        run.Press(Key.Escape);
        Assert.False(run.Game.State.Open);
        Assert.True(run.Element(PaletteHost.Elsewhere).Focused);
        run.Type("c");
        Assert.Equal("abc", run.Game.Text);
    }

    [Fact]
    public void Gives_the_keyboard_back_after_a_click_on_a_row_as_well()
    {
        using var run = PaletteHost.Start();
        run.Click(PaletteHost.Elsewhere);
        run.Game.State.Show();
        run.Ticks(10);

        run.Click(CommandPalette.RowId("undo"));

        Assert.False(run.Game.State.Open);
        Assert.True(run.Element(PaletteHost.Elsewhere).Focused);
    }

    [Fact]
    public void Keeps_the_keyboard_after_a_click_on_a_part_of_it_that_does_nothing()
    {
        using var run = PaletteHost.StartOpen(PaletteHost.Many);
        var panel = run.FrameOf(CommandPalette.PanelId);
        run.Type("co");

        // The popup's edge, the room between the box and the list, and the scroll bar.
        Vector2[] places =
        [
            new(panel.X - 6f, panel.Middle.Y),
            new(panel.Middle.X, run.FrameOf(CommandPalette.FieldId).Bottom + 3f),
            new(panel.Right - 3f, panel.Bottom - 20f),
        ];
        string typed = "co";
        foreach (var place in places)
        {
            run.ClickAt(place);
            Assert.True(run.Game.State.Open);
            Assert.True(HasKeyboard(run));
            run.Type("m");
            typed += "m";
            Assert.Equal(typed, Box(run));
        }

        Assert.Empty(run.Game.Runner.Lines);
    }
}
