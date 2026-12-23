using SuperEditor.Commands;
using SuperEditor.Palette;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Palette;

public class CommandPaletteStateTests
{
    private static readonly IReadOnlyList<IEditorCommand> Commands =
    [
        new ListedCommand("scene set", "<scene> <json>", "Changes a value."),
        new ListedCommand("scene unset", "<scene>", "Removes a value."),
        new ListedCommand("undo", "", "Takes back the last change."),
    ];

    private static CommandPaletteState Shown(string query = "")
    {
        var palette = new CommandPaletteState(Commands);
        palette.Show(query);
        return palette;
    }

    private static IEnumerable<string> Listed(CommandPaletteState palette) => palette.Matches.Select(command => command.Name);

    [Fact]
    public void Is_closed_at_first_and_has_every_command_of_the_editor()
    {
        var palette = new CommandPaletteState();

        Assert.False(palette.Open);
        Assert.Equal(CommandList.All, palette.Matches);
    }

    [Fact]
    public void Opens_with_an_empty_box_that_has_the_keyboard()
    {
        var palette = Shown();

        Assert.True(palette.Open);
        Assert.Equal("", palette.Query);
        Assert.Equal(["scene set", "scene unset", "undo"], Listed(palette));
        Assert.Equal(1, palette.Focuses);
    }

    [Fact]
    public void Opens_with_a_line_already_begun()
    {
        var palette = Shown("scene set ");

        Assert.Equal("scene set ", palette.Query);
        Assert.Same(Commands[0], palette.Written);
        Assert.Equal(["scene set"], Listed(palette));
    }

    [Fact]
    public void Opens_clean_after_it_was_left_with_something_in_it()
    {
        var palette = Shown("scene");
        palette.Step(1);
        palette.Pick(Commands[2], NotingRunner.Refusing("Nothing to undo."));
        palette.Close();
        Assert.False(palette.Open);

        palette.Show("scene");

        Assert.Null(palette.Refusal);
        Assert.Equal(0, palette.Highlighted);
    }

    [Fact]
    public void The_key_that_opens_it_closes_it_and_opens_it_empty_again()
    {
        var palette = new CommandPaletteState(Commands);

        palette.Toggle();
        Assert.True(palette.Open);

        palette.Search("undo");
        palette.Toggle();
        Assert.False(palette.Open);

        palette.Toggle();
        Assert.True(palette.Open);
        Assert.Equal("", palette.Query);
        Assert.Equal(3, palette.Matches.Count);
    }

    [Fact]
    public void Lists_what_fits_with_the_best_highlighted_as_the_box_changes()
    {
        var palette = Shown();
        var all = palette.Matches;
        palette.Step(2);

        palette.Search("unset");

        Assert.Equal("unset", palette.Query);
        Assert.Equal(["scene unset"], Listed(palette));
        Assert.Equal(0, palette.Highlighted);
        Assert.NotSame(all, palette.Matches);
        Assert.Equal(3, all.Count);

        palette.Search("aubergine");
        Assert.Empty(palette.Matches);
    }

    [Theory]
    [InlineData("scene set", null)]
    [InlineData("scene set ", "scene set")]
    [InlineData("scene set crypt", "scene set")]
    [InlineData("  scene  set  x", "scene set")]
    [InlineData("scene set\t", "scene set")]
    [InlineData("undo", null)]
    [InlineData("undo ", "undo")]
    [InlineData("scene ", null)]
    [InlineData("scene sett ", null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    public void A_command_is_being_written_once_there_is_a_space_after_its_whole_name(string query, string? written)
    {
        var palette = Shown();

        palette.Search(query);

        Assert.Equal(written, palette.Written?.Name);
        if (written is not null)
        {
            Assert.Equal([written], Listed(palette));
        }
    }

    [Fact]
    public void Looks_for_commands_again_when_the_space_after_a_name_is_taken_back()
    {
        var palette = Shown("scene set ");

        palette.Search("scene set");

        Assert.Null(palette.Written);
        Assert.Equal(["scene set", "scene unset"], Listed(palette));
    }

    [Fact]
    public void The_highlight_goes_round_at_both_ends()
    {
        var palette = Shown();

        Assert.Equal([1, 2, 0], Steps(palette, 1, 1, 1));
        Assert.Equal([2, 1, 0], Steps(palette, -1, -1, -1));
        Assert.Equal([1, 0, 2, 2], Steps(palette, 7, -7, 5, 3));
        Assert.Equal(10, palette.Steps);
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void The_highlight_stays_on_a_row_however_far_it_is_moved(int by)
    {
        var palette = Shown();
        palette.Step(2);

        palette.Step(by);

        Assert.InRange(palette.Highlighted, 0, 2);
    }

    [Fact]
    public void The_highlight_has_nowhere_to_go_when_nothing_fits()
    {
        var palette = Shown("aubergine");

        palette.Step(1);

        Assert.Equal(0, palette.Highlighted);
        Assert.Equal(0, palette.Steps);
    }

    [Fact]
    public void Enter_runs_the_highlighted_command_when_it_takes_nothing_and_closes()
    {
        var palette = Shown();
        var runner = new NotingRunner();
        palette.Step(-1);

        palette.Enter("", runner);

        Assert.Equal(["undo"], runner.Lines);
        Assert.False(palette.Open);
    }

    [Fact]
    public void Enter_puts_a_command_that_takes_arguments_in_the_box_and_then_runs_the_line()
    {
        var palette = Shown();
        var runner = new NotingRunner();

        palette.Enter("sst", runner);

        Assert.Empty(runner.Lines);
        Assert.True(palette.Open);
        Assert.Equal("scene set ", palette.Query);
        Assert.Same(Commands[0], palette.Written);
        Assert.Equal(2, palette.Focuses);

        palette.Enter("  scene set crypt [1, 2] ", runner);

        Assert.Equal(["scene set crypt [1, 2]"], runner.Lines);
        Assert.False(palette.Open);
    }

    [Fact]
    public void Enter_goes_by_what_was_typed_and_not_by_what_the_box_had_before()
    {
        var palette = Shown("scene");
        var runner = new NotingRunner();
        palette.Step(1);

        palette.Enter("undo", runner);

        Assert.Equal(["undo"], runner.Lines);
    }

    [Fact]
    public void Enter_does_nothing_when_nothing_fits()
    {
        var palette = Shown();
        var runner = new NotingRunner();

        palette.Enter("aubergine", runner);

        Assert.Empty(runner.Lines);
        Assert.True(palette.Open);
        Assert.Equal("aubergine", palette.Query);
        Assert.Equal(1, palette.Focuses);
    }

    [Fact]
    public void A_command_that_is_refused_leaves_the_palette_open_and_says_why_until_the_box_changes()
    {
        var palette = Shown();
        var runner = NotingRunner.Refusing("There's no scene attic.");

        palette.Enter("scene set attic 1", runner);

        Assert.True(palette.Open);
        Assert.Equal("There's no scene attic.", palette.Refusal);
        Assert.Equal("scene set attic 1", palette.Query);
        Assert.Equal(2, palette.Focuses);

        palette.Search("scene set attic 1");
        Assert.Equal("There's no scene attic.", palette.Refusal);

        palette.Search("scene set crypt 1");
        Assert.Null(palette.Refusal);

        runner.Answer = new CommandResult(true, "Done.");
        palette.Enter("scene set crypt 1", runner);
        Assert.False(palette.Open);
        Assert.Equal(["scene set attic 1", "scene set crypt 1"], runner.Lines);
    }

    [Fact]
    public void A_picked_command_that_is_refused_leaves_the_box_and_the_highlight_as_they_were()
    {
        var palette = Shown();
        palette.Step(2);

        palette.Pick(Commands[2], NotingRunner.Refusing("Nothing to undo."));

        Assert.True(palette.Open);
        Assert.Equal("Nothing to undo.", palette.Refusal);
        Assert.Equal("", palette.Query);
        Assert.Equal(2, palette.Highlighted);
        Assert.Equal(2, palette.Focuses);
    }

    [Fact]
    public void Searching_for_what_is_already_in_the_box_changes_nothing()
    {
        var palette = Shown("scene");
        palette.Step(1);
        var matches = palette.Matches;

        palette.Search("scene");

        Assert.Equal(1, palette.Highlighted);
        Assert.Same(matches, palette.Matches);
    }

    [Fact]
    public void Picking_a_command_goes_by_the_command_and_not_by_the_highlight()
    {
        var palette = Shown();
        var runner = new NotingRunner();

        palette.Pick(Commands[1], runner);
        Assert.Equal("scene unset ", palette.Query);
        Assert.Same(Commands[1], palette.Written);
        Assert.Equal(2, palette.Focuses);
        Assert.Empty(runner.Lines);

        palette.Pick(Commands[2], runner);
        Assert.Equal(["undo"], runner.Lines);
        Assert.False(palette.Open);
    }

    [Fact]
    public void Enter_and_a_pick_that_come_after_it_closed_do_nothing()
    {
        var palette = Shown("undo");
        var runner = new NotingRunner();
        palette.Close();

        palette.Enter("scene set crypt 1", runner);
        palette.Pick(Commands[0], runner);
        palette.Pick(Commands[2], runner);

        Assert.Empty(runner.Lines);
        Assert.False(palette.Open);
        Assert.Equal("undo", palette.Query);
        Assert.Equal(1, palette.Focuses);
    }

    /// <summary>Where the highlight is after each of these steps.</summary>
    private static IEnumerable<int> Steps(CommandPaletteState palette, params int[] steps)
    {
        List<int> highlighted = [];
        foreach (int by in steps)
        {
            palette.Step(by);
            highlighted.Add(palette.Highlighted);
        }

        return highlighted;
    }
}
