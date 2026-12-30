using SuperEditor.Files;

namespace SuperEditor.Tests.Commands;

/// <summary>Moving, turning and scaling several entities as one command.</summary>
public class SceneArrangeTests() : ProjectTests(TempProject.With(("yard", Yard)))
{
    private const string Yard = """
        {
          "entities": {
            // The way in.
            "gate": {
              "transform": {
                "position": [0, 0, 4], // from the ground
                "scale": 2,
              },
              "children": {
                "bell": { "sound": "bell.ogg" },
              },
            },
            "lever": { "transform": { "position": [1, 0, 2] }, "opens": "gate" },
          },
        }

        """;

    private const string Such = """{ "door": { "position": [0, 0, 4], "rotation": [0, 90, 0], "scale": 2 } }""";

    [Fact]
    public void Changes_only_the_lines_of_the_values_and_one_undo_takes_all_of_it_back()
    {
        var commands = Project.Commands();

        string answer = commands.Does("""scene arrange yard {"gate":{"position":[0,1,4],"rotation":[0,90,0],"scale":2.0},"lever":{"position":[2, 0, 3]},"gate/bell":{"scale":[1,2,1]}}""").Text;

        Assert.Equal("yard: gate, lever and gate/bell are arranged.", answer);
        Assert.Equal(
            Yard.Replace("[0, 0, 4], // from the ground", "[0, 1, 4], // from the ground\n        \"rotation\": [0, 90, 0],")
                .Replace("[1, 0, 2]", "[2, 0, 3]")
                .Replace("\"bell.ogg\" }", "\"bell.ogg\", \"transform\": { \"scale\": [1, 2, 1] } }"),
            Project.Read("yard"));

        commands.Does("undo");
        Assert.Equal(Yard, Project.Read("yard"));
    }

    [Fact]
    public void Says_so_when_everything_is_there_already()
    {
        Project.ChangesNothing(commands => Assert.Equal(
            "yard: gate and lever are there already.",
            commands.Does("""scene arrange yard {"gate":{"position":[0,0,4.0]},"lever":{"position":[1,0,2]}}""").Text));
    }

    [Fact]
    public void Moves_an_entity_that_places_a_scene_and_one_whose_name_has_a_space()
    {
        using var project = TempProject.YardWithLamp("""{ "entities": { "left": { "scene": "props/lamp" }, "big gate": {} } }""");

        Assert.Equal("yard: left and big gate are arranged.", project.Commands().Does("""scene arrange yard {"left":{"position":[3,0,0]},"big gate":{"scale":3}}""").Text);

        Assert.Equal(
            """{ "entities": { "left": { "scene": "props/lamp", "transform": { "position": [3, 0, 0] } }, "big gate": { "transform": { "scale": 3 } } } }""",
            project.Read("yard"));
    }

    [Theory]
    [InlineData("""{"gate":{"position":[0,1,4]},"gait":{"position":[0,0,0]}}""", "yard has no entity gait. At its top it has gate and lever.")]
    [InlineData("""{"gate":{"position":[0,1]}}""", "yard: gate can't have the position [0, 1]. It's three numbers, such as [1, 0, 2].")]
    [InlineData("""{"gate":{"position":2}}""", "yard: gate can't have the position 2. It's three numbers, such as [1, 0, 2].")]
    [InlineData("""{"gate":{"rotation":[0,"90",0]}}""", "yard: gate can't have the rotation [0, \"90\", 0]. It's three numbers, such as [1, 0, 2].")]
    [InlineData("""{"gate":{"position":[0,1e99,0]}}""", "yard: gate can't have the position [0, 1e99, 0]. It's three numbers, such as [1, 0, 2].")]
    [InlineData("""{"gate":{"scale":null}}""", "yard: gate can't have the scale null. It's one number, or three such as [1, 2, 1].")]
    [InlineData("""{"lever":{"position":[9,9,9]},"gate":{"size":2}}""", "yard: gate can't be given size. It takes a position, a rotation or a scale, as in " + Such + ".")]
    [InlineData("""{"gate":{}}""", "yard: gate is given nothing to change. It takes a position, a rotation or a scale, as in " + Such + ".")]
    [InlineData("{}", "{} doesn't say where any entity goes. That's one JSON object with each entity by its path, such as " + Such + ".")]
    public void Refuses_with_why_and_writes_nothing(string json, string why)
    {
        Project.RefusesAndChangesNothing($"scene arrange yard {json}", why);
    }

    [Fact]
    public void Changes_an_entity_inside_a_placed_scene_in_that_place_only()
    {
        using var project = TempProject.YardWithLamp("""{ "entities": { "left": { "scene": "props/lamp" } } }""");

        string lamp = project.Read("props/lamp");

        project.Commands().Does("""scene arrange yard {"left/flame":{"position":[3,0,0]}}""");

        Assert.Equal("""{ "entities": { "left": { "scene": "props/lamp", "flame/transform": { "position": [3, 0, 0] } } } }""", project.Read("yard"));
        Assert.Equal(lamp, project.Read("props/lamp"));
        Assert.Equal(
            "yard has no entity left/smoke. left places the scene props/lamp, so what's under it is in that scene. Name it there: props/lamp post/smoke.",
            project.Commands().Refuses("""scene arrange yard {"left/smoke":{"position":[3,0,0]}}"""));
    }

    [Fact]
    public void Arranges_every_entity_of_a_big_scene()
    {
        string[] names = [.. Enumerable.Range(1, 1500).Select(i => $"tree-{i}")];
        using var project = TempProject.With(("wood", $"{{ \"entities\": {{\n{string.Join(",\n", names.Select(name => $"  \"{name}\": {{ \"transform\": {{ \"position\": [0, 0, 0] }} }}"))}\n}} }}\n"));

        project.Commands().Does($"scene arrange wood {JsonValues.Object(names.Select((name, i) => (name, $"{{ \"position\": [{i}, 0, 1] }}")))}");

        Assert.Equal("[1499, 0, 1]", project.Open().Scene!.Find("tree-1500")!.Components["transform"].GetProperty("position").GetRawText());
    }
}
