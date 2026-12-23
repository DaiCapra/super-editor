using SuperEditor.Commands;
using SuperEditor.Palette;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Palette;

public class CommandSearchTests
{
    private static readonly IReadOnlyList<IEditorCommand> Commands =
    [
        new ListedCommand("light add", "<scene> <colour>", "Puts a lamp in a scene."),
        new ListedCommand("scene unset", "<scene> <entity>", "Removes a value."),
        new ListedCommand("scene set", "<scene> <entity> <json>", "Changes a value."),
        new ListedCommand("undo", "", "Takes back the last change."),
    ];

    private static IEnumerable<string> Found(string query) => Names(CommandSearch.Find(Commands, query));

    /// <summary>What a search finds in commands with these names, which have nothing else to be found by.</summary>
    private static IEnumerable<string> Found(string query, params string[] names) =>
        Names(CommandSearch.Find([.. names.Select(name => new ListedCommand(name))], query));

    private static IEnumerable<string> Names(IEnumerable<IEditorCommand> commands) => commands.Select(command => command.Name);

    [Theory]
    [InlineData("")]
    [InlineData("  \t ")]
    public void Finds_every_command_in_the_lists_order_for_no_words(string query)
    {
        Assert.Equal(["light add", "scene unset", "scene set", "undo"], Found(query));
    }

    [Theory]
    [InlineData("aubergine")]
    [InlineData("scene aubergine")]
    [InlineData("tes")]
    public void Finds_nothing_for_words_that_are_nowhere(string query)
    {
        Assert.Empty(Found(query));
    }

    [Fact]
    public void Puts_a_name_that_starts_with_the_query_first()
    {
        Assert.Equal(["set scene", "scene set"], Found("set", "scene set", "set scene"));
        Assert.Equal(["scene set", "set scene"], Found("scene s", "set scene", "scene set"));
    }

    [Fact]
    public void Puts_words_a_name_has_at_the_start_of_its_words_before_ones_inside_them()
    {
        Assert.Equal(["scene set", "scene unset"], Found("set", "scene unset", "scene set"));
        Assert.Equal(["scene set", "scene unset"], Found("set sc", "scene unset", "scene set"));
    }

    [Fact]
    public void Puts_words_inside_a_name_before_letters_spread_over_it()
    {
        Assert.Equal(["reset", "scene edit"], Found("set", "scene edit", "reset"));
    }

    [Theory]
    [InlineData("sst")]
    [InlineData("s st")]
    [InlineData("SST")]
    public void Finds_a_name_by_letters_that_are_in_it_in_order(string query)
    {
        Assert.Equal(["scene set"], Found(query, "scene set", "undo", "toss"));
    }

    [Fact]
    public void Puts_letters_spread_over_a_name_before_words_that_are_only_in_what_a_command_does()
    {
        IReadOnlyList<IEditorCommand> commands = [new ListedCommand("lamp", Summary: "Sets a light."), new ListedCommand("scene edit")];

        Assert.Equal(["scene edit", "lamp"], Names(CommandSearch.Find(commands, "set")));
    }

    [Theory]
    [InlineData("lamp", "light add")]
    [InlineData("colour", "light add")]
    [InlineData("json", "scene set")]
    [InlineData("scene removes", "scene unset")]
    [InlineData("back LAST", "undo")]
    public void Finds_a_command_by_its_arguments_and_by_what_it_does(string query, string expected)
    {
        Assert.Equal([expected], Found(query));
    }

    [Fact]
    public void Keeps_the_lists_order_for_commands_that_fit_as_well()
    {
        Assert.Equal(["scene unset", "scene set"], Found("scene").Take(2));
        Assert.Equal(["scene set", "scene unset"], Found("scene", "scene set", "scene unset"));
    }

    [Theory]
    [InlineData("UNDO")]
    [InlineData("Un")]
    public void Takes_capitals_and_small_letters_as_the_same(string query)
    {
        Assert.Equal("undo", Found(query, "scene unset", "undo").First());
    }

    [Fact]
    public void Takes_any_space_between_words_as_one()
    {
        Assert.Equal(["scene set", "scene unset"], Found("  scene \t set ", "scene unset", "scene set"));
    }

    [Theory]
    [InlineData("undo", "undo")]
    [InlineData("scene set", "scene set")]
    [InlineData("sst", "scene set")]
    public void Finds_the_editors_own_commands(string query, string expected)
    {
        Assert.Equal(expected, CommandSearch.Find(CommandList.All, query)[0].Name);
    }
}
