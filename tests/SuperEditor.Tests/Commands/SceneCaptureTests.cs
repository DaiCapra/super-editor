using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

public class SceneCaptureTests
{
    private const string Yard = """{"entities":{"big door":{"transform":{"position":[1,2,3]},"children":{"handle":{"model":"models/handle.glb","body":{}}}},"empty":{}}}""";

    [Fact]
    public void Writes_the_running_games_entities_as_people_write_a_scene_and_the_editor_reads_it()
    {
        using var project = TempProject.Yard("""{ "entities": {} }""");
        var commands = With(project, new FakeRunningGame(Yard));

        var result = commands.Does("scene capture levels/night");

        Assert.Equal("levels/night has the 3 entities of the running game, in content/scenes/levels/night.scene.", result.Text);
        string written = File.ReadAllText(Path.Combine(project.Root, "content/scenes/levels/night.scene"));
        Assert.Equal("""
            {
              "$schema": "../../.schemas/scenes.schema.json",
              "entities": {
                "big door": {
                  "transform": { "position": [1, 2, 3] },
                  "children": {
                    "handle": {
                      "model": "models/handle.glb",
                      "body": {}
                    }
                  }
                },
                "empty": {}
              }
            }

            """.ReplaceLineEndings("\n"), written);
        Assert.Contains("handle", commands.Does("scene describe levels/night").Text);

        commands.Does("undo");
        Assert.False(File.Exists(Path.Combine(project.Root, "content/scenes/levels/night.scene")));
    }

    [Fact]
    public void Says_what_no_scene_file_can_hold()
    {
        using var project = TempProject.Yard("""{ "entities": {} }""");
        var game = new FakeRunningGame(
            """{"entities":{"ghost":{}}}""",
            new LeftOut("hunger", 3, "is not a component scene files can write. Mark it first"),
            new LeftOut("model.texture", 1, "was made in code"));

        Assert.Equal(
            """
            crash has the one entity of the running game, in content/scenes/crash.scene.
            It doesn't have these, as no scene file can:
            hunger of 3 entities: it is not a component scene files can write. Mark it first.
            model.texture of one entity: it was made in code.
            """.ReplaceLineEndings("\n"),
            With(project, game).Does("scene capture crash").Text);
    }

    [Theory]
    [InlineData("scene capture yard", "There's a scene yard already, in content/scenes/yard.scene. Pick another name.")]
    [InlineData("scene capture ../night", "../night can't be a scene's name, as its file is called that too. Use letters, numbers and dashes, such as before-the-crash.")]
    [InlineData("scene capture night/", "night/ can't be a scene's name, as its file is called that too. Use letters, numbers and dashes, such as before-the-crash.")]
    [InlineData("scene capture night watch", "scene capture doesn't take watch at its end. It's written scene capture <new scene>, such as scene capture before-the-crash.")]
    public void Refuses_a_name_that_wont_do_before_it_asks_the_game(string command, string why)
    {
        using var project = TempProject.Yard("""{ "entities": {} }""");
        var before = project.Files();
        var game = new FakeRunningGame(Yard);

        Assert.Equal(why, With(project, game).Refuses(command));
        Assert.Equal(0, game.Captures);
        Assert.Equal(before, project.Files());
    }

    [Fact]
    public void Is_refused_where_no_game_can_run()
    {
        using var project = TempProject.Yard("""{ "entities": {} }""");

        Assert.Equal("No game is running here. Play it in the editor, and run this there.", new EditorCommands(project.Open()).Refuses("scene capture night"));
    }

    [Theory]
    [InlineData("{\"entities\":")]
    [InlineData("{}")]
    [InlineData("[]")]
    public void Writes_nothing_when_the_game_sends_something_else(string sent)
    {
        using var project = TempProject.Yard("""{ "entities": {} }""");
        var before = project.Files();

        Assert.Equal("The game answered with something that isn't a scene.", With(project, new FakeRunningGame(sent)).Refuses("scene capture night"));
        Assert.Equal(before, project.Files());
    }

    [Fact]
    public void Brings_one_entity_into_a_scene_with_what_is_under_it_and_what_that_names()
    {
        const string Before = """
            {
              "entities": {
                "cart": { "transform": {} }, // Drives.
                "yard-gate": {},
              },
            }
            """;
        using var project = TempProject.Yard(Before);
        var game = new FakeRunningGame(
            """{"entities":{"goblin":{"transform":{"position":[0,1,0]},"children":{"club":{"heldBy":{"value":"goblin"},"model":"models/goblin.glb"}}}}}""",
            new LeftOut("brain", 1, "is not a component scene files can write"));
        var commands = With(project, game);

        string answer = commands.Does("scene bring yard #6.0 cart/goblin-2").Text;

        Assert.Equal("#6.0", game.Asked);
        Assert.Equal("yard: cart/goblin-2 is added, as #6.0 is in the running game.\nIt doesn't have these, as no scene file can:\nbrain of one entity: it is not a component scene files can write.", answer);
        string after = project.Read("yard").ReplaceLineEndings("\n");
        Assert.Equal("""
            {
              "entities": {
                "cart": { "transform": {}, "children": {
                  "goblin-2": {
                    "transform": { "position": [0, 1, 0] },
                    "children": {
                      "club": {
                        "heldBy": { "value": "cart/goblin-2" },
                        "model": "models/goblin.glb"
                      }
                    }
                  },
                } }, // Drives.
                "yard-gate": {},
              },
            }
            """.ReplaceLineEndings("\n"), after);

        commands.Does("undo");
        Assert.Equal(Before, project.Read("yard"));
    }

    [Theory]
    [InlineData("""{"entities":{"one":{},"two":{}}}""", "scene bring yard #6.0 goblin", "The game answered with something that isn't a scene.")]
    [InlineData("""{"entities":{"one":{}}}""", "scene bring yard #6.0 gate", "yard has an entity gate already. Give this one another name.")]
    [InlineData("""{"entities":{"one":{}}}""", "scene bring yard #6.0 fence/goblin", "yard has no entity fence. At its top it has gate.")]
    public void Brings_nothing_when_that_can_not_be(string sent, string command, string why)
    {
        using var project = TempProject.Yard("""{ "entities": { "gate": {} } }""");
        var before = project.Files();

        Assert.Equal(why, With(project, new FakeRunningGame(sent)).Refuses(command));
        Assert.Equal(before, project.Files());
    }

    private static EditorCommands With(TempProject project, IRunningGame game) => new(project.Open(), author: "daniel", running: game);
}
