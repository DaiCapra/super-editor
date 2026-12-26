using System.Numerics;
using SuperEditor.Files;
using SuperEditor.Scenes;
using SuperEditor.Tests.Commands;
using Scene = SuperEditor.Scenes.Scene;

namespace SuperEditor.Tests.Scenes;

/// <summary>What a scene holds with the scenes it places laid in it, which has to be what the game makes of the same files.</summary>
public class WholeSceneTests
{
    /// <summary>A lamp that's one entity with a flame under it.</summary>
    private const string Lamp = """
        {
          "entities": {
            "lamp": {
              "transform": { "position": [0, 1, 0], "rotation": [0, 90, 0], "scale": 2 },
              "model": "models/lamp.glb",
              "children": {
                "flame": {
                  "transform": { "position": [0, 0.4, 0] },
                  "pointLight": { "color": [1, 0.6, 0.2], "range": 6, "flicker": { "speed": 3, "steps": [1, 2] } },
                  "children": { "tip": {} },
                },
              },
            },
          },
        }
        """;

    /// <summary>A torch that's two entities beside each other.</summary>
    private const string Torch = """{ "entities": { "bracket": { "model": "models/torch.glb" }, "flame": { "transform": { "position": [0, 0.5, 0] } } } }""";

    /// <summary>A scene called yard with these entities, which can place the lamp, the torch and these others.</summary>
    private static WholeScene Whole(string entities, params (string Scene, string Json)[] others)
    {
        var files = others.Append(("lamp", Lamp)).Append(("torch", Torch)).ToDictionary(file => file.Item1, file => file.Item2);
        return new WholeScene("yard", Read(entities), name => files.TryGetValue(name, out string? json) ? SceneReader.Read(json) : null);
    }

    private static Scene Read(string entities)
    {
        var reading = SceneReader.Read($$"""{ "entities": {{entities}} }""");
        Assert.Empty(reading.Problems);
        return reading.Scene!;
    }

    private static string[] Keys(WholeScene whole) => [.. whole.Scene.All.Select(entity => entity.Path)];

    /// <summary>A component on one line, by its entity's key and its name.</summary>
    private static string Component(WholeScene whole, string key, string name) => JsonValues.Spaced(whole.Scene.Find(key)!.Components[name]);

    /// <summary>What's wrong, each with the scene it's in and its line.</summary>
    private static string[] Wrong(WholeScene whole) => [.. whole.Problems.Select(problem => $"{problem.Scene}:{problem.Problem.Line}: {problem.Problem.Message}")];

    [Fact]
    public void An_entity_takes_the_place_of_the_one_at_the_top_of_the_scene_it_places()
    {
        var whole = Whole("""
            {
              "left": {
                "scene": "lamp",
                "transform": { "position": [-3, 0, 0] },
                "static": {},
                "children": { "soot": { "children": { "speck": {} } } },
              },
            }
            """);

        Assert.Empty(whole.Problems);
        Assert.Equal(["left", "left//flame", "left//flame/tip", "left/soot", "left/soot/speck"], Keys(whole));

        // What's written for it changes only those values, and the rest is as the lamp has it.
        var left = whole.Scene.Find("left")!;
        Assert.Equal(("left", null, "models/lamp.glb"), (left.Name, left.PlacedScene, left.Model));
        Assert.Equal(["transform", "model", "static"], left.Components.Keys);
        Assert.Equal(new TransformValues(new Vector3(-3f, 0f, 0f), new Vector3(0f, 90f, 0f), new Vector3(2f)), SceneTransform.Values(left));

        var given = whole.Given("left");
        Assert.Equal(["transform", "model"], given.Keys);
        Assert.Equal(new Vector3(0f, 1f, 0f), SceneTransform.Values(given)!.Value.Position);
        Assert.Empty(whole.Given("left/soot"));
    }

    [Fact]
    public void An_entity_holds_the_ones_at_the_top_of_a_scene_with_several_or_none()
    {
        var whole = Whole("""{ "left": { "scene": "torch", "children": { "soot": {} } }, "right": { "scene": "empty" } }""", ("empty", """{ "entities": {} }"""));

        Assert.Empty(whole.Problems);
        Assert.Equal(["left", "left//bracket", "left//flame", "left/soot", "right"], Keys(whole));
        Assert.Empty(whole.Scene.Find("left")!.Components);
        Assert.Equal("torch", whole.Scene.Find("left")!.PlacedScene);
        Assert.Empty(whole.Given("left"));
        Assert.False(whole.IsMissing("left"));
        Assert.Equal(["left", "left", "left", "left/soot", "right"], Keys(whole).Select(WholeScene.OwnerOf));
    }

    [Fact]
    public void Takes_the_place_of_an_entity_that_places_a_scene_itself()
    {
        var whole = Whole(
            """{ "post": { "scene": "post", "wick/model": "models/wick.glb", "flame/tip/model": "models/tip.glb" }, "pair": { "scene": "pair", "one/bracket/model": "models/new.glb" } }""",
            ("post", """{ "entities": { "lamp": { "scene": "lamp", "transform": { "scale": 1 }, "children": { "wick": {} } } } }"""),
            ("pair", """{ "entities": { "one": { "scene": "torch" }, "two": { "scene": "torch" } } }"""));

        Assert.Empty(whole.Problems);
        Assert.Equal(
            ["post", "post//flame", "post//flame/tip", "post//wick", "pair", "pair//one", "pair//one//bracket", "pair//one//flame", "pair//two", "pair//two//bracket", "pair//two//flame"],
            Keys(whole));
        Assert.Equal("{ \"position\": [0, 1, 0], \"rotation\": [0, 90, 0], \"scale\": 1 }", Component(whole, "post", "transform"));
        Assert.Equal("models/wick.glb", whole.Scene.Find("post//wick")!.Model);
        Assert.Equal("models/tip.glb", whole.Scene.Find("post//flame/tip")!.Model);
        Assert.Equal(("models/new.glb", "models/torch.glb"), (whole.Scene.Find("pair//one//bracket")!.Model, whole.Scene.Find("pair//two//bracket")!.Model));
    }

    [Fact]
    public void Changes_an_entity_inside_one_placing_value_by_value_and_lists_as_a_whole()
    {
        var whole = Whole("""
            {
              "left": { "scene": "lamp" },
              "right": { "scene": "lamp", "flame/pointLight": { "range": 9, "flicker": { "steps": [4] } }, "flame/tip/transform": { "scale": 3 } },
            }
            """);

        Assert.Empty(whole.Problems);
        Assert.Equal("""{ "color": [1, 0.6, 0.2], "range": 9, "flicker": { "speed": 3, "steps": [4] } }""", Component(whole, "right//flame", "pointLight"));
        Assert.Equal("""{ "scale": 3 }""", Component(whole, "right//flame/tip", "transform")); // It had none, so it's added.
        Assert.Equal("""{ "color": [1, 0.6, 0.2], "range": 6, "flicker": { "speed": 3, "steps": [1, 2] } }""", Component(whole, "left//flame", "pointLight"));
        Assert.Equal("models/lamp.glb", whole.Scene.Find("right")!.Model);
    }

    [Fact]
    public void Takes_out_what_is_null_in_one_placing_only()
    {
        var whole = Whole("""
            {
              "whole": { "scene": "lamp" },
              "dark": { "scene": "lamp", "flame": null, "model": null, "children": { "flame": { "model": "models/bulb.glb" } } },
              "unlit": { "scene": "lamp", "flame/pointLight": null, "flame/tip": null },
              "bare": { "scene": "torch", "flame": null },
            }
            """);

        Assert.Empty(whole.Problems);
        Assert.Equal(
            ["whole", "whole//flame", "whole//flame/tip", "dark", "dark/flame", "unlit", "unlit//flame", "bare", "bare//bracket"],
            Keys(whole));
        Assert.False(whole.Scene.Find("dark")!.HasModel);
        Assert.Equal(["transform"], whole.Scene.Find("unlit//flame")!.Components.Keys);
        Assert.True(whole.Scene.Find("whole//flame")!.Has("pointLight"));
    }

    /// <summary>As the game does, when a component and an entity have the same path.</summary>
    [Fact]
    public void Takes_out_the_entity_and_not_the_component_with_the_same_path()
    {
        var whole = Whole("""{ "left": { "scene": "one", "glow": null } }""", ("one", """{ "entities": { "top": { "glow": 1, "children": { "glow": {} } } } }"""));

        Assert.Empty(whole.Problems);
        Assert.Equal(["left"], Keys(whole));
        Assert.True(whole.Scene.Find("left")!.Has("glow"));
    }

    [Theory]
    [InlineData("\"models/a.glb\"", "\"models/b.glb\"", """{ "value": "models/b.glb" }""")]
    [InlineData("\"models/a.glb\"", """{ "tint": [1, 0, 0] }""", """{ "value": "models/a.glb", "tint": [1, 0, 0] }""")]
    [InlineData("""{ "value": "models/a.glb", "tint": [1, 0, 0] }""", "\"models/b.glb\"", """{ "value": "models/b.glb", "tint": [1, 0, 0] }""")]
    [InlineData("""{ "a": { "b": 1, "c": 2 } }""", """{ "a": 3 }""", """{ "a": 3 }""")]
    [InlineData("""{ "a": 1, "a": 2 /* twice */ }""", """{ "b": 3, }""", """{ "a": 2, "b": 3 }""")]
    public void Writes_a_component_over_another_whichever_way_each_is_written(string under, string written, string both)
    {
        var whole = Whole($$"""{ "left": { "scene": "one", "model": {{written}} } }""", ("one", $$"""{ "entities": { "top": { "model": {{under}} } } }"""));

        Assert.Equal(both, Component(whole, "left", "model"));
    }

    [Theory]
    [InlineData("""{ "scene": "lamp", "flam/pointLight": {} }""", "\"flam/pointLight\" changes \"flam\" in lamp, which has no entity there.")]
    [InlineData("""{ "scene": "lamp", "lamp/flame/pointLight": {} }""", "\"lamp/flame/pointLight\" changes \"lamp/flame\" in lamp, which has no entity there.")]
    [InlineData("""{ "scene": "torch", "soot/model": "a.glb", "children": { "soot": {} } }""", "\"soot/model\" changes \"soot\" in torch, which has no entity there.")]
    [InlineData("""{ "leaf/model": "a.glb", "children": { "leaf": {} } }""", "\"leaf/model\" changes \"leaf\" in a placed scene, and this entity places none.")]
    [InlineData("""{ "scene": "lamp", "flam": null }""", "\"flam\" is null, which takes it out of lamp, and that has no entity or component there.")]
    [InlineData("""{ "scene": "lamp", "flam/pointLight": null }""", "\"flam/pointLight\" is null, which takes it out of lamp, and that has no entity or component there.")]
    [InlineData("""{ "scene": "lamp", "flame/scene": "torch" }""", "\"flame/scene\" can't be changed from outside its scene. Only components can.")]
    [InlineData("""{ "scene": "lamp", "flame/children": {} }""", "\"flame/children\" can't be changed from outside its scene. Only components can.")]
    public void Says_what_is_wrong_with_a_change_to_a_placed_scene(string entity, string why)
    {
        var whole = Whole($$"""{ "left": {{entity}} }""");

        Assert.Equal([$"yard:1: {why}"], Wrong(whole));
        Assert.Equal("left", Assert.Single(whole.Problems).Problem.Entity);
    }

    [Fact]
    public void Says_so_when_a_child_beside_a_placed_scene_has_a_name_that_is_in_it()
    {
        var whole = Whole("""{ "left": { "scene": "torch", "children": { "flame": { "model": "models/fire.glb" }, "smoke": {} } } }""");

        Assert.Equal(["yard:1: \"flame\" is in torch already. To change it here, write its path before the component, as in \"flame/transform\"."], Wrong(whole));
        Assert.Equal("left/flame", Assert.Single(whole.Problems).Problem.Entity);

        // Both are there to see, as one of them has to be given another name.
        Assert.Equal(["left", "left//bracket", "left//flame", "left/flame", "left/smoke"], Keys(whole));

        // Where the scene with the mistake is placed itself, the two would be known by the same names.
        var placed = Whole("""{ "post": { "scene": "post" } }""", ("post", """{ "entities": { "lamp": { "scene": "lamp", "children": { "flame": { "sound": 1 } } } } }"""));
        Assert.Equal(["post", "post//flame", "post//flame/tip"], Keys(placed));
        Assert.StartsWith("post:1: \"flame\" is in lamp already.", Assert.Single(Wrong(placed)));
    }

    [Fact]
    public void Says_a_mistake_in_a_scene_once_however_often_that_is_placed_and_not_what_follows_from_it()
    {
        var whole = Whole(
            """{ "one": { "scene": "post", "lost/model": "a.glb" }, "two": { "scene": "post" }, "three": { "scene": "broken", "arm/model": "a.glb", "arm": null }, "four": { "scene": "gone", "arm/model": "a.glb" } }""",
            ("post", """{ "entities": { "lamp": { "scene": "lamp", "flam/pointLight": {} } } }"""),
            ("broken", """{ "entities": { "arm": 3, "leg": {}, "foot": {} } }"""));

        Assert.Equal(["post:1: \"flam/pointLight\" changes \"flam\" in lamp, which has no entity there."], Wrong(whole));
        Assert.Equal(["four"], whole.Unplaced.Select(unplaced => unplaced.Way));
        Assert.True(whole.IsMissing("four"));
    }

    [Fact]
    public void Knows_what_each_component_goes_over()
    {
        var whole = Whole(
            """{ "one": { "scene": "twice", "flame/pointLight": { "range": 9 }, "model": "a.glb", "flame/static": {} } }""",
            ("twice", """{ "entities": { "top": { "scene": "once", "flame/pointLight": { "range": 7 } } } }"""),
            ("once", """{ "entities": { "post": { "model": "post.glb", "children": { "flame": { "pointLight": { "range": 5, "shadows": true } } } } } }"""));

        // The nearest scene has changed the light already, and nothing has the last one.
        Assert.Equal("""{ "range": 7, "shadows": true }""", whole.Under("one", "flame/pointLight")?.GetRawText());
        Assert.Equal("\"post.glb\"", whole.Under("one", "model")?.GetRawText());
        Assert.Null(whole.Under("one", "flame/static"));
        Assert.Null(whole.Under("one", "static"));
        Assert.Null(whole.Under("two", "model"));
    }

    [Fact]
    public void Finds_an_entity_by_the_path_it_has_from_where_its_scene_is_placed()
    {
        WholeScene Named(string json) => new("it", SceneReader.Read(json).Scene!, _ => null);

        Assert.Equal(["flame"], Named(Lamp).Inside.Select(entity => entity.Name));
        Assert.Equal("lamp/flame/tip", Named(Lamp).FindInside("flame/tip")!.Path);
        Assert.Null(Named(Lamp).FindInside("lamp"));
        Assert.Null(Named(Lamp).FindInside("flame/tip/end"));
        Assert.Equal("bracket", Named(Torch).FindInside("bracket")!.Path);
        Assert.Null(Named(Torch).FindInside(""));
    }

    [Fact]
    public void Reads_everything_the_sample_places()
    {
        using var sample = CommandProject.Sample();
        var session = sample.Open();

        Assert.Empty(session.Problems);
        Assert.Equal(["torch-left//bracket", "torch-left//flame"], session.Placed.Where(placed => placed.Owner == "torch-left").Skip(1).Select(placed => placed.Key));
    }
}
