using SuperEditor.Commands;
using SuperEditor.Palette;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Palette;

public class CommandPaletteStateTests
{
    private static readonly IReadOnlyList<EditorCommand> Commands =
    [
        new ListedCommand("scene set", "<scene> <json>", "Changes a value."),
        new ListedCommand("scene unset", "<scene>", "Removes a value."),
        new ListedCommand("undo", "", "Takes back the last change."),
    ];

    private readonly NotingRunner _runner = new();

    private static CommandPaletteState Shown(string query = "")
    {
        var palette = new CommandPaletteState(Commands);
        palette.Show(query);
        return palette;
    }

    [Fact]
    public void Is_closed_at_first_and_has_every_command_of_the_editor()
    {
        var palette = new CommandPaletteState();

        Assert.False(palette.Open);
        Assert.Equal(CommandList.All, palette.Matches.Select(match => ((CommandMatch)match).Command));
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
        // It opens with a line already begun, so this is also what a space that's taken back does.
        var palette = Shown("scene set ");
        Assert.Same(Commands[0], palette.Written);

        palette.Search(query);

        Assert.Equal(written, palette.Written?.Name);
        Assert.Equal(written is null ? CommandSearch.Find(Commands, query) : [new CommandMatch(palette.Written!)], palette.Matches);
    }

    [Fact]
    public void The_highlight_goes_round_at_both_ends_and_has_nowhere_to_go_when_nothing_fits()
    {
        var palette = Shown();

        Assert.Equal([1, 2, 0], Steps(palette, 1, 1, 1));
        Assert.Equal([2, 1, 0], Steps(palette, -1, -1, -1));
        Assert.Equal([1, 0, 2, 2], Steps(palette, 7, -7, 5, 3));
        Assert.Equal([0, 1], Steps(palette, int.MaxValue, int.MinValue));
        Assert.Equal(12, palette.Steps);

        palette.Search("aubergine");
        Assert.Equal([0], Steps(palette, 1));
        Assert.Equal(12, palette.Steps);
    }

    [Fact]
    public void Enter_goes_by_what_was_typed_and_not_by_what_the_box_had_before()
    {
        var palette = Shown("scene");
        palette.Step(1);

        palette.Enter("sst", _runner);
        Assert.Empty(_runner.Lines);
        Assert.Equal("scene set ", palette.Query);
        Assert.Equal(2, palette.Focuses);

        palette.Enter("  scene set crypt [1, 2] ", _runner);
        Assert.Equal(["scene set crypt [1, 2]"], _runner.Lines);
        Assert.False(palette.Open);
    }

    [Fact]
    public void A_command_that_is_refused_leaves_everything_as_it_was_and_says_why_until_the_box_changes()
    {
        var palette = Shown("scene");
        palette.Step(1);
        var matches = palette.Matches;
        var runner = NotingRunner.Refusing("Nothing to undo.");

        palette.Pick(Commands[2], runner);

        // Enter sends the text that's in the box already.
        palette.Search("scene");
        Assert.True(palette.Open);
        Assert.Equal(("Nothing to undo.", "scene", 1, 2), (palette.Refusal, palette.Query, palette.Highlighted, palette.Focuses));
        Assert.Same(matches, palette.Matches);

        palette.Search("undo");
        Assert.Null(palette.Refusal);

        runner.Answer = new CommandResult(true, "Done.");
        palette.Enter("undo", runner);
        Assert.False(palette.Open);
        Assert.Equal(["undo", "undo"], runner.Lines);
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
    public void Enter_and_a_pick_that_come_after_it_closed_do_nothing()
    {
        var palette = Shown("undo");
        palette.Close();

        palette.Enter("scene set crypt 1", _runner);
        palette.Pick(Commands[0], _runner);
        palette.Pick(Commands[2], _runner);

        Assert.Empty(_runner.Lines);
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
