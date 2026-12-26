namespace SuperEditor.Tests.Commands;

/// <summary>The lines of code that a rename or a move of an entity lists, as they still have its old path.</summary>
public class SceneCodeLinesTests : IDisposable
{
    private const string Code = """
        // door is the way in, and "the door is heavy" says so.
        var door = scene.Find("door");
        var knob = scene.Find("door/handle/knob");
        string model = "models/door.glb";
        string other = "door/hinge";
        var lamp = scene.Find("hall/lamp/flame");
        var flame = scene.Find(placed, "flame");
        """;

    private readonly TempProject _project = TempProject.YardWithLamp("""
        { "entities": { "door": { "children": { "handle": { "children": { "knob": {} } } } }, "hall": { "children": { "lamp": { "scene": "props/lamp" } } } } }
        """);

    public SceneCodeLinesTests()
    {
        _project.WriteFile(Path.Combine(_project.Root, "src", "Game.cs"), Code);
        _project.WriteFile(Path.Combine(_project.Root, "obj", "Built.cs"), Code);
    }

    [Theory]
    [InlineData("rename yard door gate", "yard: door is gate now.", "src/Game.cs:2", "src/Game.cs:3")]
    [InlineData("move yard door/handle /", "yard: door/handle is handle now.", "src/Game.cs:3")]
    [InlineData("rename yard hall room", "yard: hall is room now.", "src/Game.cs:6")]
    [InlineData("rename props/lamp post/flame fire", "props/lamp: post/flame is post/fire now.", "src/Game.cs:6", "src/Game.cs:7")]
    public void Lists_the_whole_texts_that_are_the_old_path_or_one_under_it(string command, string answer, params string[] lines)
    {
        Assert.Equal(
            $"{answer}\nThese lines of code have the old path too and weren't changed:\n{string.Join('\n', lines)}",
            _project.Commands().Does($"scene {command}").Text);
        Assert.Equal(Code, File.ReadAllText(Path.Combine(_project.Root, "src", "Game.cs")));
    }

    [Fact]
    public void Says_nothing_of_code_when_none_has_it() =>
        Assert.Equal("props/lamp: post is stand now.", _project.Commands().Does("scene rename props/lamp post stand").Text);

    public void Dispose() => _project.Dispose();
}
