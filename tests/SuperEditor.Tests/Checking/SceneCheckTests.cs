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
    [InlineData("""{ "entities": { "lamp": 3 } }""", """The entity "lamp" must be an object of components.""", null)]
    [InlineData("""{ "entities": { "": {} } }""", "An entity needs a name.", null)]
    [InlineData("""{ "entities": { "hall/door": {} } }""", """The name "hall/door" has a slash in it, which paths use between names.""", null)]
    [InlineData("""{ "entities": { "door": {}, "door": {} } }""", """Two entities here are named "door". Only the first is read.""", null)]
    [InlineData("""{ "entities": { "hall": { "children": { "door": {}, "door": {} } } } }""", """Two entities here are named "door". Only the first is read.""", "hall")]
    [InlineData("""{ "entities": { "hall": { "children": 3 } } }""", "Entities are written as an object, with each entity under its name.", "hall")]
    [InlineData("""{ "entities": { "door": { "model": "a", "model": "b" } } }""", """The entity "door" has "model" twice. Only the first is read.""", "door")]
    [InlineData("""{ "entities": { "door": { "children": { "leaf": {} }, "scene": 4 } } }""", "\"scene\" names the scene placed here, such as \"props/torch\".", "door")]
    [InlineData("""{ "entities": { "hall": { "children": { "ghost": { "scene": "props/ghost" } } } } }""", "\"ghost\" places props/ghost, which isn't among the scenes.", "hall/ghost")]
    [InlineData("""{ "entities": { "mirror": { "scene": "halls/one" } } }""", "\"mirror\" places halls/one, which is the scene it's in, so it would never end.", "mirror")]
    public void Finds_each_mistake_with_its_file_line_and_entity(string json, string text, string? entity)
    {
        // On the second line, as every mistake would be on the first otherwise.
        Project.Write("halls/one", "// A hall.\n" + json);

        var problem = Assert.Single(Check(Project));

        Assert.Equal($"content/scenes/halls/one.json:2: {text}", problem.ToString());
        Assert.Equal(entity, problem.Entity);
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

        Assert.Equal(["""content/scenes/props/torch.json:3: "flame" places props/flame, which isn't among the scenes."""], Found());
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
                """content/scenes/crypt.json:3: "north/way//back" places crypt, which is the scene it's in, so it would never end.""",
                """content/scenes/hall.json:1: "back//north/way" places hall, which is the scene it's in, so it would never end.""",
            ],
            Found());
        Assert.Equal(["north/way", "back"], Check(Project).Select(problem => problem.Entity));
    }

    [Fact]
    public void Finds_a_file_that_cannot_be_read_where_it_is_and_not_where_it_is_placed()
    {
        Project.Write("crypt", """{ "entities": { "torch": { "scene": "props/torch" } } }""");
        string torch = Project.Write("props/torch", "{\n  \"entities\"");
        Assert.StartsWith("content/scenes/props/torch.json:2: ", Assert.Single(Found()));

        using (new FileStream(torch, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.StartsWith("content/scenes/props/torch.json:1: The file couldn't be read: ", Assert.Single(Found()));
        }
    }
}
