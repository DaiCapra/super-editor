using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

public class CommandLookupTests
{
    private static readonly IReadOnlyList<IEditorCommand> Commands =
    [
        new ListedCommand("play"),
        new ListedCommand("play from", "<scene>"),
        new ListedCommand("scene set", "<scene> <json>"),
    ];

    [Theory]
    [InlineData("play", "play", "")]
    [InlineData("play crypt", "play", "crypt")]
    [InlineData("scene set", "scene set", "")]
    [InlineData("scene set crypt [1, 2]", "scene set", "crypt [1, 2]")]
    public void Finds_the_command_a_line_starts_with_and_what_comes_after_its_name(string line, string name, string after)
    {
        AssertNamed(name, after, line);
    }

    [Theory]
    [InlineData("play from", "")]
    [InlineData("play from crypt", "crypt")]
    public void Takes_a_name_of_two_words_before_one_of_a_single_word(string line, string after)
    {
        AssertNamed("play from", after, line);
    }

    [Theory]
    [InlineData("  scene set crypt", "crypt")]
    [InlineData("scene  set  x", "x")]
    [InlineData("scene\tset\r\nx", "x")]
    [InlineData("scene set   ", "")]
    [InlineData("scene set  a   b ", "a   b ")]
    public void Takes_any_space_around_the_words_of_a_name_and_keeps_the_rest_as_it_is(string line, string after)
    {
        AssertNamed("scene set", after, line);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("scene")]
    [InlineData("scene ")]
    [InlineData("scene sett crypt")]
    [InlineData("set scene")]
    [InlineData("players")]
    [InlineData("Play")]
    [InlineData("scene Set crypt")]
    public void Finds_nothing_when_a_line_does_not_start_with_a_whole_name_as_it_is_written(string line)
    {
        Assert.Null(CommandLookup.Named(Commands, line));
    }

    [Fact]
    public void Finds_every_command_of_the_editor_by_its_example()
    {
        foreach (var command in CommandList.All)
        {
            Assert.Same(command, CommandLookup.Named(CommandList.All, command.Example)?.Command);
        }
    }

    private static void AssertNamed(string name, string after, string line)
    {
        var named = CommandLookup.Named(Commands, line);

        Assert.NotNull(named);
        Assert.Equal(name, named.Value.Command.Name);
        Assert.Equal(after, named.Value.After);
    }
}
