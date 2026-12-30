using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Scenes;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Checking;

public class SceneCheckTests() : ProjectTests(new TempProject())
{
    private static IReadOnlyList<ContentProblem> Check(TempProject project)
    {
        var scenes = new SceneFolder(project.Scenes);
        return SceneCheck.Of(scenes, ProjectFolder.Of(scenes));
    }

    /// <summary>What's wrong with the project's scenes, as <c>check</c> prints it.</summary>
    private string[] Found() => [.. Check(Project).Select(problem => problem.ToString())];

    [Fact]
    public void Finds_nothing_wrong_with_the_sample_or_with_no_scenes()
    {
        using var sample = CommandProject.Sample();
        Assert.Empty(Check(sample));

        Assert.Empty(Found());
        Directory.Delete(Project.Scenes);
        Assert.Empty(Found());
    }

    [Theory]
    [InlineData("""[]""", """A scene file is an object with its entities under "entities".""", null)]
    [InlineData("""{ "entities": [] }""", "Entities are written as an object, with each entity under its name.", null)]
    [InlineData("""{ "entities": {}, "entities": {} }""", """The file has "entities" twice. Only the first is read.""", null)]
    [InlineData("""{ "$schema": "a", "$schema": "b", "entities": {} }""", """The file has "$schema" twice. Only the first is read.""", null)]
    [InlineData("""{ "lights": {}, "entities": {} }""", "\"lights\" isn't something a scene has. Its entities go under \"entities\".", null)]
    [InlineData("""{ }""", """The file has no "entities", which is where a scene has its entities.""", null)]
    [InlineData("""{ "entities": { "lamp": 3 } }""", """The entity "lamp" must be an object of components.""", null)]
    [InlineData("""{ "entities": { "": {} } }""", "An entity needs a name.", null)]
    [InlineData("""{ "entities": { "hall/door": {} } }""", """The name "hall/door" has a slash in it, which paths use between names.""", null)]
    [InlineData("""{ "entities": { "door": {}, "door": {} } }""", """Two entities here are named "door". Only the first is read.""", null)]
    [InlineData("""{ "entities": { "hall": { "children": { "door": {}, "door": {} } } } }""", """Two entities here are named "door". Only the first is read.""", "hall")]
    [InlineData("""{ "entities": { "hall": { "children": 3 } } }""", "Entities are written as an object, with each entity under its name.", "hall")]
    [InlineData("""{ "entities": { "door": { "model": "a", "model": "b" } } }""", """The entity "door" has "model" twice. Only the first is read.""", "door")]
    [InlineData("""{ "entities": { "door": { "light": { "range": 1, "range": 2 } } } }""", """The entity "door" has "range" twice in "light". Only the last is read.""", "door")]
    [InlineData("""{ "entities": { "door": { "sign": "\ud800" } } }""", "A name or a text here has a \\u escape for half a letter, with the other half missing.", "door")]
    [InlineData("""{ "entities": { "hall": { "children": { "door": { "leaf/model": "a.glb" } } } } }""", "\"leaf/model\" changes \"leaf\" in a placed scene, and this entity places none.", "hall/door")]
    [InlineData("""{ "entities": { "door": { "children": { "leaf": {} }, "scene": 4 } } }""", "\"scene\" names the scene placed here, such as \"rooms/hall\".", "door")]
    [InlineData("""{ "entities": { "hall": { "children": { "ghost": { "scene": "props/ghost" } } } } }""", "\"ghost\" places props/ghost, which isn't among the scenes.", "hall/ghost")]
    [InlineData("""{ "entities": { "mirror": { "scene": "halls/one" } } }""", "\"mirror\" places halls/one, which is the scene it's in, so it would never end.", "mirror")]
    public void Finds_each_mistake_with_its_file_line_and_entity(string json, string text, string? entity)
    {
        // On the second line, as every mistake would be on the first otherwise.
        Project.Write("halls/one", "// A hall.\n" + json);

        var problem = Assert.Single(Check(Project));

        Assert.Equal($"content/scenes/halls/one.scene:2: {text}", problem.ToString());
        Assert.Equal(entity, problem.Entity);
    }

    [Theory]
    [InlineData("""{ "entities": { "post": {}, "glass": {}, "hook": {} } }""", "A prefab has one entity at its top, and this one has 3. Put them under one, as its children.", "glass")]
    [InlineData("""{ "entities": { "post": { "scene": "hall" } } }""", "\"post\" places the scene hall, and a prefab can only place prefabs.", "post")]
    [InlineData("""{ "entities": { "post": { "prefab": "props/ghost" } } }""", "\"post\" places props/ghost.prefab, which isn't among the prefabs.", "post")]
    [InlineData("""{ "entities": { "post": { "prefab": "props/lamp" } } }""", "\"post\" places props/lamp.prefab, which is the prefab it's in, so it would never end.", "post")]
    public void Finds_each_mistake_of_a_prefab_in_its_own_file(string json, string text, string entity)
    {
        Project.Write("hall", """{ "entities": {} }""");
        Project.Write("props/lamp.prefab", "// A lamp.\n" + json);

        var problem = Assert.Single(Check(Project));

        Assert.Equal($"content/prefabs/props/lamp.prefab:2: {text}", problem.ToString());
        Assert.Equal(entity, problem.Entity);
    }

    [Fact]
    public void Finds_a_mistake_in_how_a_scene_is_placed_on_the_line_it_is_on()
    {
        Project.Write("props/torch", """{ "entities": { "bracket": {}, "flame": {} } }""");
        Project.Write("crypt", """
            {
              "entities": {
                "left": {
                  "transform": {},
                  "scene": "props/torch",
                  "flam/pointLight": { "range": 9 },
                  "children": {
                    "bracket": {},
                  },
                },
                "right": {
                  "transform": {},
                  "scene": "props/lamp",
                },
              },
            }
            """);

        Assert.Equal(
            [
                """content/scenes/crypt.scene:6: "flam/pointLight" changes "flam" in props/torch, which has no entity there.""",
                """content/scenes/crypt.scene:8: "bracket" is in props/torch already. To change it here, write its path before the component, as in "bracket/transform".""",
                """content/scenes/crypt.scene:13: "right" places props/lamp, which isn't among the scenes.""",
            ],
            Found());
        Assert.Equal(["left", "left/bracket", "right"], Check(Project).Select(problem => problem.Entity));
    }

    [Theory]
    [InlineData("props/Torch")]
    [InlineData("Props/torch")]
    [InlineData("props/torch.scene")]
    [InlineData("../scenes/props/torch")]
    [InlineData("")]
    public void Takes_a_placed_scene_only_by_the_name_a_game_knows_it_by(string name)
    {
        Project.Write("props/torch", """{ "entities": { "flame": {} } }""");
        Project.Write("crypt", $$"""{ "entities": { "torch": { "scene": "{{name}}" } } }""");

        Assert.StartsWith($"content/scenes/crypt.scene:1: \"torch\" places {name}, which isn't among the scenes", Assert.Single(Found()));
    }

    [Fact]
    public void Knows_which_entity_a_mistake_is_about_that_the_game_found()
    {
        var scene = SceneReader.Read("""
            {
              "entities": {
                "door": {
                  "children": { "handle": {} }
                },
                "door frame": {
                  "model": 4
                },
                "door": {}
              }
            }
            """).Scene;
        ContentProblem About(int? line, string text) => SceneCheck.About(ContentProblem.FromGame($"scenes/crypt.scene{(line is null ? "" : $":{line}")}: {text}", name => name), scene);

        Assert.Equal(("door/handle", "entities.door.children.handle"), (About(4, "door/handle model is missing").Entity, About(4, "door/handle model is missing").Field));
        Assert.Equal("door frame", About(7, "door frame model must be text").Entity);
        Assert.Equal("door", About(3, "door frame is not a component scene files can write").Entity);
        Assert.Equal("door", About(9, "door is there twice").Entity);
        Assert.Equal("door", About(5, "door/leaf must be an object, with its components in it").Entity);
        Assert.Equal("door", About(null, "door model must be text").Entity);
        Assert.Equal((null, null), (About(9, "gate must be an object, with its components in it").Entity, About(9, "gate must be an object").Field));
        Assert.Equal((null, "entities"), (About(1, "entities is missing").Entity, About(1, "entities is missing").Field));
        Assert.Null(SceneCheck.About(ContentProblem.FromGame("scenes/crypt.scene:3: this is not valid JSON: no", name => name), null).Field);
    }

    [Theory]
    [InlineData("door/handle model must be text", "model", null)]
    [InlineData("door/handle model.fade.end is missing", "model", "fade.end")]
    [InlineData("door/handle pointLight.range must be a number", "pointLight", "range")]
    [InlineData("door/handle leaf/pointLight.range must be a number", "leaf/pointLight", "range")]
    [InlineData("door/handle light: A light must have a colour.", "light", null)]
    [InlineData("door/handle light.colors[1] must be text", "light", "colors[1]")]
    [InlineData("door/handle lightning is not a component", null, null)]
    [InlineData("door/handle is there twice", null, null)]
    [InlineData("door/handle/knob must be an object", null, null)]
    [InlineData("The entity \"handle\" has \"range\" twice in \"light\". Only the last is read.", "light", null)]
    [InlineData("The entity \"handle\" has \"model\" twice. Only the first is read.", "model", null)]
    [InlineData("The entity \"handle\" must be an object of components.", null, null)]
    public void Knows_which_component_and_field_a_mistake_is_in(string text, string? component, string? field)
    {
        var scene = SceneReader.Read("""
            { "entities": { "door": { "children": { "handle": { "model": 4, "light": {}, "handle": {}, "pointLight": {}, "leaf/pointLight": {} } } } } }
            """).Scene!;

        Assert.Equal((component, field), SceneCheck.PartOf(new ContentProblem(null, 1, text), scene.Find("door/handle")!));
    }

    [Fact]
    public void Names_the_field_of_an_entity_as_its_place_in_the_file()
    {
        Project.Write("crypt", """{ "entities": { "hall": { "children": { "ghost": { "scene": "props/ghost" } } }, "lamp": 3 } }""");

        Assert.Equal(["entities.hall.children.ghost", null], Check(Project).OrderBy(problem => problem.Field is null).Select(problem => problem.Field));
    }

    [Fact]
    public void Finds_what_is_missing_once_however_many_scenes_place_the_one_that_names_it()
    {
        Project.Write("props/torch", """
            {
              "entities": {
                "flame": { "scene": "props/flame" },
              },
            }
            """);
        foreach (string scene in (string[])["cellar", "crypt", "yard"])
        {
            Project.Write(scene, """{ "entities": { "left": { "scene": "props/torch" }, "right": { "scene": "props/torch" } } }""");
        }

        Assert.Equal(["""content/scenes/props/torch.scene:3: "flame" places props/flame, which isn't among the scenes."""], Found());
    }

    [Fact]
    public void Finds_a_loop_in_the_scenes_that_are_part_of_it_and_no_other()
    {
        Project.Write("crypt", """
            {
              "entities": {
                "north": { "children": { "way": { "scene": "hall" } } },
              },
            }
            """);
        Project.Write("hall", """{ "entities": { "back": { "scene": "crypt" } } }""");
        Project.Write("yard", """{ "entities": { "stairs": { "scene": "crypt" } } }""");

        Assert.Equal(
            [
                """content/scenes/crypt.scene:3: "north/way//back" places crypt, which is the scene it's in, so it would never end.""",
                """content/scenes/hall.scene:1: "back//north/way" places hall, which is the scene it's in, so it would never end.""",
            ],
            Found());
        Assert.Equal(["north/way", "back"], Check(Project).Select(problem => problem.Entity));
    }

    [Fact]
    public void Finds_a_file_that_cannot_be_read_where_it_is_and_not_where_it_is_placed()
    {
        Project.Write("crypt", """{ "entities": { "torch": { "scene": "props/torch" } } }""");
        string torch = Project.Write("props/torch", "{\n  \"entities\"");
        Assert.StartsWith("content/scenes/props/torch.scene:2: ", Assert.Single(Found()));

        using (new FileStream(torch, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.StartsWith("content/scenes/props/torch.scene:1: The file couldn't be read: ", Assert.Single(Found()));
        }
    }
}
