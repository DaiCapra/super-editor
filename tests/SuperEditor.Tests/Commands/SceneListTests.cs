using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

/// <summary>The open project's list of scenes follows a command that makes a scene, and its undo and redo.</summary>
public class SceneListTests() : ProjectTests(TempProject.With(("yard", """{ "entities": { "gate": { "model": "gate.glb" } } }""")))
{
    [Fact]
    public void A_new_scene_is_listed_at_once_and_goes_and_comes_with_undo_and_redo()
    {
        var session = Project.Open("gate");
        var commands = new EditorCommands(session, author: "daniel");

        commands.Does("scene extract yard gate props/gate");
        Assert.Equal(["props/gate", "yard"], session.Names);
        Assert.Equal("yard", session.Name);
        Assert.Equal("gate", session.Selected);
        Assert.Empty(session.Problems);
        Assert.True(session.Whole!.Scene.Find("gate")!.HasModel);

        commands.Does("undo");
        Assert.Equal(["yard"], session.Names);
        commands.Does("redo");
        Assert.Equal(["props/gate", "yard"], session.Names);
        Assert.Empty(session.Problems);
    }

    [Fact]
    public void Undoing_a_scene_that_is_open_goes_back_to_the_one_it_was_made_from()
    {
        var session = Project.Open();
        var commands = new EditorCommands(session, author: "daniel");
        commands.Does("scene extract yard gate gate");
        session.Open("gate");

        commands.Does("undo");

        Assert.Equal("yard", session.Name);
        Assert.NotNull(session.Scene!.Find("gate"));
    }

    [Fact]
    public void A_captured_scene_is_listed_at_once()
    {
        var session = Project.Open();

        new EditorCommands(session, running: new FakeRunningGame("""{"entities":{"ghost":{"transform":{}}}}""")).Does("scene capture seen");

        Assert.Equal(["seen", "yard"], session.Names);
    }
}
