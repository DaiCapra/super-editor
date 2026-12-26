using SuperEditor.Commands;
using SuperEditor.Palette;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Palette;

public class CommandSearchTests
{
    private static readonly IReadOnlyList<EditorCommand> Commands =
    [
        new ListedCommand("light add", "<scene> <colour>", "Puts a lamp in a scene."),
        new ListedCommand("scene unset", "<scene> <entity>", "Removes a value."),
        new ListedCommand("scene set", "<scene> <entity> <json>", "Changes a value."),
        new ListedCommand("undo", "", "Takes back the last change."),
    ];

    /// <summary>The names of the commands a search finds, with a comma between them.</summary>
    private static string Found(IReadOnlyList<EditorCommand> commands, string query) =>
        string.Join(", ", CommandSearch.Find(commands, query).Select(match => ((CommandMatch)match).Command.Name));

    [Theory]
    [InlineData("", "light add, scene unset, scene set, undo")]
    [InlineData("  \t ", "light add, scene unset, scene set, undo")]
    [InlineData("aubergine", "")]
    [InlineData("scene aubergine", "")]
    [InlineData("tes", "")]
    [InlineData("lamp", "light add")]
    [InlineData("colour", "light add")]
    [InlineData("json", "scene set")]
    [InlineData("scene removes", "scene unset")]
    [InlineData("back LAST", "undo")]
    [InlineData("scene", "scene unset, scene set, light add")]
    public void Finds_commands_by_their_name_their_arguments_and_what_they_do(string query, string expected) =>
        Assert.Equal(expected, Found(Commands, query));

    /// <summary>The commands here have nothing but their names to be found by.</summary>
    [Theory]
    // A name that starts with the query comes first.
    [InlineData("set", "scene set, set scene", "set scene, scene set")]
    [InlineData("scene s", "set scene, scene set", "scene set, set scene")]
    // Words at the start of a name's words come before ones inside them.
    [InlineData("set", "scene unset, scene set", "scene set, scene unset")]
    [InlineData("set sc", "scene unset, scene set", "scene set, scene unset")]
    // Words inside a name come before letters spread over it, which have to be in order.
    [InlineData("set", "scene edit, reset", "reset, scene edit")]
    [InlineData("sst", "scene set, undo, toss", "scene set")]
    [InlineData("s st", "scene set, undo, toss", "scene set")]
    [InlineData("SST", "scene set, undo, toss", "scene set")]
    // Ones that fit as well keep the list's order.
    [InlineData("scene", "scene set, scene unset", "scene set, scene unset")]
    [InlineData("scene", "scene unset, scene set", "scene unset, scene set")]
    // Capitals and small letters are the same, and so is any space between words.
    [InlineData("UNDO", "scene unset, undo", "undo")]
    [InlineData("Un", "scene unset, undo", "undo, scene unset")]
    [InlineData("  scene \t set ", "scene unset, scene set", "scene set, scene unset")]
    public void Puts_the_best_name_first(string query, string names, string expected) =>
        Assert.Equal(expected, Found([.. names.Split(", ").Select(name => new ListedCommand(name))], query));

    [Fact]
    public void Puts_letters_spread_over_a_name_before_words_that_are_only_in_what_a_command_does() =>
        Assert.Equal("scene edit, lamp", Found([new ListedCommand("lamp", Summary: "Sets a light."), new ListedCommand("scene edit")], "set"));

    [Theory]
    [InlineData("undo", "undo")]
    [InlineData("scene set", "scene set")]
    [InlineData("sst", "scene set")]
    [InlineData("set", "set")]
    public void Finds_the_editors_own_commands(string query, string expected) =>
        Assert.Equal(expected, Found(CommandList.All, query).Split(", ")[0]);
}
