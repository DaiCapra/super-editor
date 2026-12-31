namespace SuperEditor.Tests.Commands;

/// <summary>Setting several values of an entity as one command.</summary>
public class SceneChangeTests() : ProjectTests(TempProject.YardWithLamp(Yard))
{
    private const string Yard = """
        {
          "entities": {
            "sign": { "model": "models/sign.glb", "transform": { "position": [1, 0, 2] } }, // By the road.
            "left": { "scene": "props/lamp" },
          },
        }

        """;

    [Fact]
    public void Changes_only_the_values_it_names_and_one_undo_takes_them_all_back()
    {
        var commands = Project.Commands();

        Assert.Equal(
            "yard: model.value and transform.position of sign are changed.",
            commands.Does("""scene change yard sign {"model.value": "models/post.glb", "transform.position": [3, 0, 2]}""").Text);
        Assert.Equal(Yard.Replace("sign.glb", "post.glb").Replace("[1, 0, 2]", "[3, 0, 2]"), Project.Read("yard"));

        commands.Does("undo");
        Assert.Equal(Yard, Project.Read("yard"));
    }

    [Fact]
    public void Changes_what_is_inside_a_placed_scene_in_that_place()
    {
        Assert.Equal("yard: flame/pointLight.range of left is changed.", Project.Commands().Does("""scene change yard left {"flame/pointLight.range": 4}""").Text);

        Assert.Contains("""{ "scene": "props/lamp", "flame/pointLight": { "range": 4 } }""", Project.Read("yard"));
    }

    [Fact]
    public void Says_so_when_the_entity_has_the_values_already()
    {
        Project.ChangesNothing(commands => Assert.Equal("yard: sign has that already.", commands.Does("""scene change yard sign {"transform.position": [1, 0, 2.0]}""").Text));
    }

    [Fact]
    public void Changes_nothing_when_one_value_is_refused_or_there_is_none()
    {
        const string Such = """{ "pointLight.range": 4, "transform.position": [1, 0, 2] }""";
        Project.ChangesNothing(commands =>
        {
            Assert.Equal(
                "yard: sign places no scene, so there's no flame in it to change. An entity of yard itself is named by its path.",
                commands.Refuses("""scene change yard sign {"transform.position": [3, 0, 2], "flame/pointLight.range": 4}"""));
            Assert.Equal($"{{}} doesn't say what changes. That's one JSON object with each value by its name, such as {Such}.", commands.Refuses("scene change yard sign {}"));
        });
    }
}
