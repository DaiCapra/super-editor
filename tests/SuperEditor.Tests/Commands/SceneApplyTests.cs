namespace SuperEditor.Tests.Commands;

/// <summary>Moving what an entity writes over a placed scene into that scene's own file.</summary>
public class SceneApplyTests
{
    private const string Yard = """
        {
          "entities": {
            "left": {
              "scene": "props/lamp",
              "transform": { "position": [1, 0, 0], "scale": 2 },
              "flame/pointLight": { "range": 9 },
              "model": { "opacity": 0.5 },
            },
            "right": { "scene": "props/lamp" },
            "dim": { "scene": "props/lamp", "flame/pointLight": { "range": 1 }, "model": "dim.glb" },
          },
        }

        """;

    [Fact]
    public void A_value_goes_to_the_source_and_leaves_no_empty_component_behind()
    {
        using var project = TempProject.YardWithLamp(Yard);
        project.Write("street", """{ "entities": { "a": { "scene": "props/lamp" }, "b": { "scene": "yard" } } }""");
        var commands = project.Commands();

        string answer = commands.Does("scene apply yard left flame/pointLight.range").Text;

        Assert.Equal("props/lamp: post/flame pointLight.range is 9, and yard left has it from there. street a and yard right follow it too.", answer);
        Assert.Equal(TempProject.Lamp.Replace("\"range\": 6", "\"range\": 9"), project.Read("props/lamp"));
        Assert.Equal(Yard.Replace("      \"flame/pointLight\": { \"range\": 9 },\n", ""), project.Read("yard"));

        commands.Does("undo");
        Assert.Equal(TempProject.Lamp, project.Read("props/lamp"));
        Assert.Equal(Yard, project.Read("yard"));
    }

    [Fact]
    public void A_field_beside_a_main_value_written_alone_is_laid_over_it()
    {
        using var project = TempProject.YardWithLamp(Yard);

        project.Commands().Does("scene apply yard left model");

        Assert.Contains("""  "model": { "value": "models/lamp.glb", "opacity": 0.5 },""", project.Read("props/lamp"));
        Assert.DoesNotContain("opacity", project.Read("yard"));
    }

    [Theory]
    [InlineData("model")]
    [InlineData("model.value")]
    public void A_main_value_written_alone_goes_over_one_that_is(string value)
    {
        using var project = TempProject.YardWithLamp(Yard);

        project.Commands().Does($"scene apply yard dim {value}");

        Assert.Equal(TempProject.Lamp.Replace("models/lamp.glb", "dim.glb"), project.Read("props/lamp"));
    }

    [Fact]
    public void A_main_value_written_alone_goes_in_the_field_of_a_whole_component()
    {
        using var project = TempProject.YardWithLamp(Yard);
        project.Write("props/lamp", TempProject.Lamp.Replace("\"models/lamp.glb\"", """{ "value": "models/lamp.glb", "opacity": 1 }"""));

        project.Commands().Does("scene apply yard dim model");

        Assert.Equal(TempProject.Lamp.Replace("\"models/lamp.glb\"", """{ "value": "dim.glb", "opacity": 1 }"""), project.Read("props/lamp"));
    }

    [Fact]
    public void Where_the_placing_entity_stands_can_be_applied_too()
    {
        using var project = TempProject.YardWithLamp(Yard);

        Assert.Equal(
            "props/lamp: post transform.position is [1, 0, 0], and yard left has it from there. yard right and yard dim follow it too.",
            project.Commands().Does("scene apply yard left transform.position").Text);

        Assert.Equal(TempProject.Lamp.Replace("[0, 2, 0]", "[1, 0, 0]"), project.Read("props/lamp"));
        Assert.Contains("\"transform\": { \"scale\": 2 }", project.Read("yard"));
    }

    [Fact]
    public void A_component_the_source_lacks_goes_there_whole()
    {
        using var project = TempProject.YardWithLamp("""
            {
              "entities": {
                "left": { "scene": "props/lamp", "flame/flicker": { "speed": 2, "by": 1 } },
              },
            }
            """);

        project.RefusesAndChangesNothing("scene apply yard left flame/flicker.speed", "props/lamp has no flicker on post/flame for speed to go in. Apply the whole flicker.");
        Assert.Equal(
            "props/lamp: post/flame flicker is { \"speed\": 2, \"by\": 1 }, and yard left has it from there. No other place changes with it.",
            project.Commands().Does("scene apply yard left flame/flicker").Text);
        Assert.Contains("\"flicker\": { \"speed\": 2, \"by\": 1 }", project.Read("props/lamp"));
        Assert.Contains("\"left\": { \"scene\": \"props/lamp\" }", project.Read("yard"));
    }

    [Fact]
    public void What_the_source_has_from_another_scene_is_written_over_that_one_there()
    {
        const string Hall = """
            { "entities": { "a": { "scene": "props/lamp" }, "b": { "scene": "props/lamp", "flame/pointLight": { "color": [1, 1, 1] } } } }
            """;
        using var project = TempProject.YardWithLamp("""
            { "entities": { "hall": { "scene": "props/hall", "a/flame/pointLight": { "range": 3 }, "b/flame/pointLight": { "range": 4 } } } }
            """);
        project.Write("props/hall", Hall);
        var before = SceneExtractTests.Laid(project, "yard");
        var commands = project.Commands();

        Assert.StartsWith("props/hall: a flame/pointLight.range is 3,", commands.Does("scene apply yard hall a/flame/pointLight.range").Text);
        commands.Does("scene apply yard hall b/flame/pointLight");

        Assert.Equal(before, SceneExtractTests.Laid(project, "yard"));
        Assert.Equal(TempProject.Lamp, project.Read("props/lamp"));
        Assert.Contains("\"a\": { \"scene\": \"props/lamp\", \"flame/pointLight\": { \"range\": 3 } }", project.Read("props/hall"));
        Assert.Contains("\"flame/pointLight\": { \"color\": [1, 1, 1], \"range\": 4 }", project.Read("props/hall"));
        Assert.Equal("{ \"entities\": { \"hall\": { \"scene\": \"props/hall\" } } }", project.Read("yard").TrimEnd());
    }

    [Fact]
    public void A_scene_whose_one_top_entity_places_another_gets_it_written_there()
    {
        using var project = TempProject.YardWithLamp("""{ "entities": { "it": { "scene": "props/tall", "transform": { "scale": 4 }, "flame/pointLight": { "range": 3 } } } }""");
        project.Write("props/tall", """{ "entities": { "lamp": { "scene": "props/lamp" } } }""");
        var before = SceneExtractTests.Laid(project, "yard");

        project.Commands().Does("scene apply yard it transform.scale");
        project.Commands().Does("scene apply yard it flame/pointLight");

        Assert.Equal(before, SceneExtractTests.Laid(project, "yard"));
        Assert.Equal("""{ "entities": { "lamp": { "scene": "props/lamp", "transform": { "scale": 4 }, "flame/pointLight": { "range": 3 } } } }""", project.Read("props/tall"));
        Assert.Equal("""{ "entities": { "it": { "scene": "props/tall" } } }""", project.Read("yard"));
    }

    [Fact]
    public void A_name_of_an_entity_inside_is_written_as_the_source_has_it()
    {
        using var project = TempProject.YardWithLamp("""{ "entities": { "left": { "scene": "props/lamp", "lights": ["left/flame", "left"], "watches": "gate" }, "gate": {} } }""");

        project.RefusesAndChangesNothing("scene apply yard left watches", "yard: left watches names gate, which isn't in props/lamp, so that scene can't say so. It has to stay here.");
        project.Commands().Does("scene apply yard left lights");

        Assert.Contains("\"lights\": [\"post/flame\", \"post\"]", project.Read("props/lamp"));
    }

    [Theory]
    [InlineData("right model", "yard: right model isn't set here, so there's nothing to apply.")]
    [InlineData("right transform.position", "yard: right transform.position isn't set here, so there's nothing to apply.")]
    [InlineData("post model", "yard: post places no scene, so what it has is its own already.")]
    [InlineData("torch model", "yard: torch only holds what's in props/torch, which has several entities at its top and so none that its model could go to.")]
    [InlineData("torch flame", "yard: flame is taken out of torch, and only a value can be applied to props/torch. To take it out everywhere, run scene unset yard torch flame and then scene remove props/torch flame.")]
    [InlineData("right flame/pointLight", "yard: flame/pointLight is taken out of right, and only a value can be applied to props/lamp. To take it out everywhere, run scene unset yard right flame/pointLight and then scene unset props/lamp post/flame pointLight.")]
    [InlineData("lost model", "There's no scene props/gone. The project has props/lamp, props/torch and yard.")]
    [InlineData("right wick/light", "yard: right places props/lamp, which has no entity wick. From right on it has flame.")]
    public void Refuses_what_can_not_be_applied(string what, string why)
    {
        using var project = TempProject.YardWithLamp("""
            {
              "entities": {
                "right": { "scene": "props/lamp", "flame/pointLight": null },
                "post": { "model": "post.glb" },
                "torch": { "scene": "props/torch", "model": "x.glb", "flame": null },
                "lost": { "scene": "props/gone", "model": "x.glb" },
              },
            }
            """);

        project.RefusesAndChangesNothing($"scene apply yard {what}", why);
    }

    [Fact]
    public void Keeps_the_lines_and_comments_of_the_source()
    {
        using var project = TempProject.YardWithLamp("""{ "entities": { "left": { "scene": "props/lamp", "flame/pointLight": { "range": 9, "shadows": true } } } }""");
        const string Lamp = """
            {
              "entities": {
                "post": {
                  "children": {
                    "flame": {
                      // Warm.
                      "pointLight": {
                        "color": [1, 0.6, 0.2], // like a candle
                        "range": 6, // far enough
                      },
                    },
                  },
                },
              },
            }

            """;
        project.Write("props/lamp", Lamp);

        project.Commands().Does("scene apply yard left flame/pointLight");

        Assert.Equal(Lamp.Replace("6, // far enough\n", "9, // far enough\n            \"shadows\": true,\n"), project.Read("props/lamp"));
    }
}
