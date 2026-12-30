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
              "$schema": "../.schemas/scene.json",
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
        Assert.Equal(3, scene.All.Count);

        var handle = scene.Find("door/handle")!;
        Assert.Equal("handle", handle.Name);
        Assert.Equal("models/handle.glb", handle.Model);
        Assert.Equal(8, handle.Line);
        Assert.Same(handle, Assert.Single(scene.Find("door")!.Children));

        var torch = scene.Find("torch")!;
        Assert.Equal("props/torch", torch.PlacedScene);
        Assert.True(torch.Has("transform"));
        Assert.False(torch.Has("scene"), "\"scene\" is the format's own word, not a component.");
        Assert.False(torch.HasModel);
    }

    [Fact]
    public void Reads_a_file_with_no_entities_as_an_empty_scene_and_says_so_when_they_are_missing()
    {
        var empty = SceneReader.Read("""{ "entities": {} }""");
        Assert.Empty(empty.Problems);
        Assert.Empty(empty.Scene!.Entities);

        var missing = SceneReader.Read("// Nothing yet.\n{ \"$schema\": \"scenes.schema.json\" }");
        Assert.Empty(missing.Scene!.Entities);
        Assert.Equal(new SceneProblem(2, "The file has no \"entities\", which is where a scene has its entities."), Assert.Single(missing.Problems));
    }

    [Fact]
    public void Reports_what_a_scene_does_not_have_at_its_top_and_reads_the_entities_all_the_same()
    {
        var reading = SceneReader.Read("""
            {
              "$schema": "../.schemas/scenes.schema.json",
              "lights": { "sun": {} },
              "entities": { "door": {} },
              "Entities": {},
            }
            """);

        Assert.Equal(["door"], reading.Scene!.Entities.Select(entity => entity.Name));
        Assert.Equal(
            [
                new SceneProblem(3, "\"lights\" isn't something a scene has. Its entities go under \"entities\"."),
                new SceneProblem(5, "\"Entities\" isn't something a scene has. Its entities go under \"entities\"."),
            ],
            reading.Problems);
    }

    [Fact]
    public void Reports_a_key_written_twice_inside_a_component_where_the_second_is()
    {
        var reading = SceneReader.Read("""
            {
              "entities": {
                "hall": {
                  "children": {
                    "torch": {
                      "pointLight": {
                        "range": 6,
                        "color": [1, 1, 1],
                        "range": 9,
                      },
                      "path": { "points": [{ "x": 1 }, { "x": 2,
                        "x": 3 }] },
                    },
                  },
                },
              },
            }
            """);

        Assert.Equal(
            [
                new SceneProblem(9, "The entity \"torch\" has \"range\" twice in \"pointLight\". Only the last is read.", "hall/torch"),
                new SceneProblem(12, "The entity \"torch\" has \"x\" twice in \"path\". Only the last is read.", "hall/torch"),
            ],
            reading.Problems);
        Assert.Equal(2, reading.Scene!.Find("hall/torch")!.Components.Count);
    }

    [Fact]
    public void Knows_the_line_of_each_key_of_an_entity()
    {
        var torch = SceneReader.Read("""
            {
              "entities": {
                "torch": {
                  "scene": "props/torch",
                  "flame/pointLight": { "range": 9 },
                },
              },
            }
            """).Scene!.Find("torch")!;

        Assert.Equal([3, 4, 5, 3], new[] { torch.Line, torch.LineOf("scene"), torch.LineOf("flame/pointLight"), torch.LineOf("model") });
    }

    [Theory]
    [InlineData("\"models/door.glb\"", "models/door.glb")]
    [InlineData("{ \"value\": \"models/door.glb\", \"tint\": [1, 0, 0] }", "models/door.glb")]
    [InlineData("{ \"tint\": [1, 0, 0] }", "{ \"tint\": [1, 0, 0] }")]
    [InlineData("4", "4")]
    public void Reads_a_model_that_is_written_as_its_value_or_with_all_its_fields(string written, string model) =>
        Assert.Equal(model, SceneReader.Read($$"""{ "entities": { "door": { "model": {{written}} } } }""").Scene!.Find("door")!.Model);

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
    [InlineData("[]", 1, "A scene file is an object")]
    [InlineData("{\n  \"entities\": {\n    \"door\": {\n", 4)]
    [InlineData("{ \"entities\": {} }\n}", 2)]
    // A name with half a letter written as an escape.
    [InlineData("{ \"entities\": { \"do\\ud800or\": {} } }", 1, "\\u")]
    [InlineData("{ \"entities\": { \"door\": { \"mo\\ud800del\": 1 } } }", 1, "\\u")]
    [InlineData("{ \"entities\": { \"door\": { \"scene\": \"props\\ud800\" } } }", 1, "\\u")]
    [InlineData("{\n \"entities\": { \"door\": {\n \"lock\": { \"ke\\ud800y\": 1 } } } }", 3, "\\u")]
    [InlineData("{ \"entities\": {},\n \"to\\ud800p\": 1 }", 2, "\\u")]
    public void Gives_no_scene_for_a_file_that_is_not_a_scene_and_says_where_it_goes_wrong(string text, int line, string says = "")
    {
        var reading = SceneReader.Read(text);

        Assert.Null(reading.Scene);
        var problem = Assert.Single(reading.Problems);
        Assert.Equal(line, problem.Line);
        Assert.Contains(says, problem.Message);
        Assert.DoesNotContain("LineNumber", problem.Message);
    }

    [Fact]
    public void Shows_a_model_named_with_half_a_letter_as_the_file_writes_it()
    {
        var reading = SceneReader.Read("{ \"entities\": { \"door\": { \"model\": \"models/do\\ud800or.glb\" } } }");

        Assert.Equal("\"models/do\\ud800or.glb\"", reading.Scene!.Find("door")!.Model);
        Assert.Equal("door", Assert.Single(reading.Problems).Entity);
    }

    [Fact]
    public void Refuses_a_prefab_that_is_named_with_its_extension()
    {
        var read = SceneReader.Read("""{ "entities": { "torch": { "prefab": "props/torch.prefab" } } }""");

        Assert.Equal("\"prefab\" names the prefab placed here with no extension.", Assert.Single(read.Problems).Message);
        Assert.Null(read.Scene!.Find("torch")!.PlacedScene);
    }
}
