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
    // A name of two words comes before one of a single word.
    [InlineData("play from", "play from", "")]
    [InlineData("play from crypt", "play from", "crypt")]
    // Any space can go around the words of a name, and the rest is kept as it is.
    [InlineData("  scene set crypt", "scene set", "crypt")]
    [InlineData("scene  set  x", "scene set", "x")]
    [InlineData("scene\tset\r\nx", "scene set", "x")]
    [InlineData("scene set   ", "scene set", "")]
    [InlineData("scene set  a   b ", "scene set", "a   b ")]
    [InlineData("play  a   b ", "play", "a   b ")]
    public void Finds_the_command_a_line_starts_with_and_what_comes_after_its_name(string line, string name, string after)
    {
        var named = CommandLookup.Named(Commands, line);

        Assert.NotNull(named);
        Assert.Equal(name, named.Value.Command.Name);
        Assert.Equal(after, named.Value.After);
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
}
