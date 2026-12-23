using SuperEditor.Scenes;

namespace SuperEditor.Tests.Scenes;

public class SceneReaderTests
{
    [Fact]
    public void Reads_entities_with_their_components_children_and_paths()
    {
        var reading = SceneReader.Read("""
            // A door with a handle, and a torch placed beside it.
            {
              "entities": {
                "door": {
                  "model": "models/door.glb",
                  "children": {
                    "handle": { "model": "models/handle.glb", },
                  },
                },
                "torch": { "scene": "props/torch", "transform": { "position": [1, 2, 3] } },
              },
            }
            """);

        Assert.Empty(reading.Problems);
        var scene = reading.Scene!;
        Assert.Equal(["door", "torch"], scene.Entities.Select(entity => entity.Name));
        Assert.Equal(3, scene.Count);

        var handle = scene.Find("door/handle")!;
        Assert.Equal("handle", handle.Name);
        Assert.Equal("models/handle.glb", handle.Model);
        Assert.Equal(7, handle.Line);
        Assert.Same(handle, Assert.Single(scene.Find("door")!.Children));

        var torch = scene.Find("torch")!;
        Assert.Equal("props/torch", torch.PlacedScene);
        Assert.True(torch.Has("transform"));
        Assert.False(torch.Has("scene"), "\"scene\" is the format's own word, not a component.");
        Assert.False(torch.HasModel);
    }

    [Fact]
    public void Passes_over_keys_beside_the_entities()
    {
        var reading = SceneReader.Read("""{ "$schema": "../.schemas/scene.json", "entities": { "floor": {} } }""");

        Assert.Empty(reading.Problems);
        Assert.NotNull(reading.Scene!.Find("floor"));
    }

    [Fact]
    public void Reads_a_file_with_no_entities_as_an_empty_scene()
    {
        var reading = SceneReader.Read("{}");

        Assert.Empty(reading.Problems);
        Assert.Empty(reading.Scene!.Entities);
    }

    [Fact]
    public void Leaves_out_an_entity_that_is_wrong_and_says_which_line_it_is_on()
    {
        var reading = SceneReader.Read("""
            {
              "entities": {
                "door": {},
                "door": { "model": "models/other.glb" },
                "hall/door": {},
                "": {},
                "lamp": 3,
                "floor": {},
              },
            }
            """);

        Assert.Equal(["door", "floor"], reading.Scene!.Entities.Select(entity => entity.Name));
        Assert.False(reading.Scene.Find("door")!.HasModel, "The first of two entities with one name is the one read.");
        Assert.Equal([4, 5, 6, 7], reading.Problems.Select(problem => problem.Line));
        Assert.Contains("Two entities here are named \"door\"", reading.Problems[0].Message);
        Assert.Contains("slash", reading.Problems[1].Message);
        Assert.Contains("needs a name", reading.Problems[2].Message);
        Assert.Contains("\"lamp\" must be an object", reading.Problems[3].Message);
    }

    [Fact]
    public void Reports_a_key_written_twice_in_an_entity_and_keeps_the_first()
    {
        var reading = SceneReader.Read("""
            {
              "entities": {
                "door": {
                  "model": "models/door.glb",
                  "model": "models/gate.glb",
                  "scene": 4,
                },
              },
            }
            """);

        var door = reading.Scene!.Find("door")!;
        Assert.Equal("models/door.glb", door.Model);
        Assert.Null(door.PlacedScene);
        Assert.Equal([5, 6], reading.Problems.Select(problem => problem.Line));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("[]", 1)]
    [InlineData("{\n  \"entities\": {\n    \"door\": {\n", 4)]
    [InlineData("{ \"entities\": {} }\n}", 2)]
    public void Gives_no_scene_for_a_file_that_is_not_a_scene_and_says_where_it_goes_wrong(string text, int line)
    {
        var reading = SceneReader.Read(text);

        Assert.Null(reading.Scene);
        var problem = Assert.Single(reading.Problems);
        Assert.Equal(line, problem.Line);
        Assert.DoesNotContain("LineNumber", problem.Message);
    }

    [Theory]
    [InlineData("{ \"entities\": { \"do\\ud800or\": {} } }")]
    [InlineData("{ \"entities\": { \"door\": { \"mo\\ud800del\": 1 } } }")]
    [InlineData("{ \"entities\": { \"door\": { \"scene\": \"props\\ud800\" } } }")]
    public void Gives_no_scene_and_says_so_for_a_name_with_half_a_letter_written_as_an_escape(string text)
    {
        var reading = SceneReader.Read(text);

        Assert.Null(reading.Scene);
        var problem = Assert.Single(reading.Problems);
        Assert.Equal(1, problem.Line);
        Assert.Contains("\\u", problem.Message);
    }

    [Fact]
    public void Shows_a_model_named_with_half_a_letter_as_the_file_writes_it()
    {
        var reading = SceneReader.Read("{ \"entities\": { \"door\": { \"model\": \"models/do\\ud800or.glb\" } } }");

        Assert.Equal("\"models/do\\ud800or.glb\"", reading.Scene!.Find("door")!.Model);
    }
}
