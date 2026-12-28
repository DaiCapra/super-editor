using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Commands;

/// <summary>Making a scene of its own out of an entity. Everything has to be as it was, seen from the scene it was in.</summary>
public class SceneExtractTests
{
    private const string Yard = """
        // The yard.
        {
          "$schema": "../.schemas/scenes.schema.json",
          "entities": {
            // The way in.
            "gate": {
              // Hung a little high.
              "transform": { "position": [0, 0.1, 4], "rotation": [0, 90, 0], "scale": 2 },
              "model": "gate.glb", // of oak
              "children": {
                // It rings.
                "bell": { "sound": "bell.ogg", "near": "gate" },
              },
            }, // from the shop
            "lever": { "opens": "gate/bell" },
          },
        }

        """;

    [Fact]
    public void Splits_the_entity_into_what_it_is_and_where_it_is()
    {
        using var project = TempProject.With(("yard", Yard));
        var commands = project.Commands();

        string answer = Extracts(project, "yard", "gate", "props/gate");

        Assert.Equal("yard: gate is a scene of its own now, props/gate in content/scenes/props/gate.scene, and places that where it was.", answer);
        Assert.Equal("""
            {
              "$schema": "../../.schemas/scenes.schema.json",
              "entities": {
                "gate": {
                  // Hung a little high.
                  "transform": { "scale": 2 },
                  "model": "gate.glb", // of oak
                  "children": {
                    // It rings.
                    "bell": { "sound": "bell.ogg", "near": "gate" },
                  },
                },
              }
            }

            """, project.Read("props/gate"));
        Assert.Equal("""
            // The yard.
            {
              "$schema": "../.schemas/scenes.schema.json",
              "entities": {
                // The way in.
                "gate": {
                  "scene": "props/gate",
                  "transform": { "position": [0, 0.1, 4], "rotation": [0, 90, 0] },
                }, // from the shop
                "lever": { "opens": "gate/bell" },
              },
            }

            """, project.Read("yard"));

        commands.Does("undo");
        Assert.Equal(Yard, project.Read("yard"));
        Assert.False(File.Exists(project.FileOf("props/gate")));
        commands.Does("redo");
        Assert.Contains("\"scene\": \"props/gate\"", project.Read("yard"));
        Assert.True(File.Exists(project.FileOf("props/gate")));
    }

    [Fact]
    public void An_entity_under_another_names_its_own_parts_from_the_top_of_the_new_scene()
    {
        using var project = TempProject.With(("yard", """
            { "entities": { "hut": { "transform": {}, "children": {
              "door": { "opensWith": ["hut/door/leaf/knob", "hut/door"], "children": { "leaf": { "of": "hut/door", "children": { "knob": {} } } } }
            } } } }
            """));

        project.Commands().Does("scene extract yard hut/door door");

        // The game counts such a path from the entity that places the scene, so there it leads where it did.
        var made = SceneReader.Read(project.Read("door")).Scene!;
        Assert.Equal("""["door/leaf/knob", "door"]""", JsonValues.Spaced(made.Find("door")!.Components["opensWith"]));
        Assert.Equal("\"door\"", JsonValues.Spaced(made.Find("door/leaf")!.Components["of"]));
        var session = project.Open();
        session.Open("yard");
        Assert.NotNull(session.Whole!.Scene.Find("hut/door//leaf/knob"));
    }

    [Fact]
    public void What_names_an_entity_outside_stays_where_that_can_be_named()
    {
        using var project = TempProject.YardWithLamp("""
            {
              "entities": {
                "door": {
                  "transform": { "position": [1, 0, 0] },
                  // Not without the lever.
                  "opensWith": "lever", // or the key
                  "children": {
                    "bolt": { "near": ["door", "left/flame"], "model": "bolt.glb" },
                    "light": { "scene": "props/lamp", "flame/follows": { "target": "lever" }, "flame/pointLight": { "range": 2 } },
                  },
                },
                "left": { "scene": "props/lamp" },
                "lever": { "opens": "door/light/flame" },
              },
            }
            """);

        string answer = Extracts(project, "yard", "door", "door");

        Assert.EndsWith(" door opensWith, door/bolt near and door/light flame/follows name entities that aren't in it, and stayed in yard.", answer);
        Assert.Contains("""
                "door": {
                  "scene": "door",
                  "transform": { "position": [1, 0, 0] },
                  // Not without the lever.
                  "opensWith": "lever", // or the key
                  "bolt/near": ["door", "left/flame"],
                  "light/flame/follows": { "target": "lever" },
                },
            """, project.Read("yard"));
        string made = project.Read("door");
        Assert.DoesNotContain("lever", made);
        Assert.Contains("""  "bolt": { "model": "bolt.glb" },""", made);
        Assert.Contains("\"flame/pointLight\": { \"range\": 2 }", made);
    }

    [Theory]
    [InlineData("""{ "scene": "props/lamp" }""")]
    [InlineData("""{ "scene": "props/lamp", "transform": { "position": [1, 0, 0] }, "flame/pointLight": { "range": 9 }, "model": null }""")]
    [InlineData("""{ "scene": "props/lamp", "flame": null, "transform": { "scale": 3 }, "children": { "moth": { "near": "it/post" } } }""")]
    [InlineData("""{ "scene": "props/torch", "transform": { "rotation": [0, 1, 0] }, "flame/model": "big.glb", "children": { "hook": {} } }""")]
    [InlineData("""{ "scene": "props/lamp", "transform": null }""")]
    [InlineData("""{ "transform": { "position": [1, 2, 3], "scale": [1, 2, 3] } }""")]
    [InlineData("""{ "transform": {} }""")]
    [InlineData("""{ "children": { "a": {}, "b": { "children": { "c": { "transform": {} } } } } }""")]
    [InlineData("{}")]
    public void Everything_is_as_it_was(string it)
    {
        using var project = TempProject.YardWithLamp($$"""{ "entities": { "it": {{it}}, "other": {} } }""");

        Extracts(project, "yard", "it", "new/it");
    }

    [Fact]
    public void Everything_in_the_sample_is_as_it_was_whichever_entity_becomes_a_scene()
    {
        using var sample = CommandProject.Sample();
        foreach (string entity in sample.Open().Scene!.All.Select(entity => entity.Path).ToList())
        {
            Extracts(sample, "crypt", entity, "made");
            sample.Commands().Does("undo");
        }
    }

    [Fact]
    public void What_another_scene_changes_in_it_still_reaches_it()
    {
        using var project = TempProject.With(
            ("yard", Yard),
            ("town", """{ "entities": { "one": { "scene": "yard", "gate/transform": { "scale": 5 }, "gate/bell/sound": "gong.ogg", "lever": null, "rings": "one/gate/bell" }, "two": { "scene": "yard", "gate/bell": null } } }"""));
        var before = Laid(project, "town");

        project.Commands().Does("scene extract yard gate gate");

        Assert.Equal(before, Laid(project, "town"));
    }

    [Fact]
    public void A_model_called_what_an_entity_is_stays_in_the_scene_when_the_schema_says_it_is_none()
    {
        using var project = CommandProject.Sample();
        project.Write("yard", """{ "entities": { "cube": {}, "box": { "model": "cube", "opens": "cube" }, "crate": { "model": { "value": "cube", "color": [1, 0, 0] } } } }""");

        Assert.EndsWith(" box opens names an entity that isn't in it, and stayed in yard.", Extracts(project, "yard", "box", "box"));
        Assert.DoesNotContain("stayed", Extracts(project, "yard", "crate", "crate"));
        project.Commands().Does("scene rename yard cube block");
        Assert.Contains("\"cube\"", project.Read("box"));
        Assert.Contains("\"opens\": \"block\"", project.Read("yard"));
    }

    [Theory]
    [InlineData("gait gate", "yard has no entity gait. At its top it has gate and lever.")]
    [InlineData("gate yard", "There's a scene yard already, in content/scenes/yard.scene. Pick another name.")]
    [InlineData("gate props//gate", "props//gate can't be a scene's name, as its file is called that too. Use letters, numbers and dashes, such as before-the-crash.")]
    [InlineData("gate ../gate", "../gate can't be a scene's name, as its file is called that too. Use letters, numbers and dashes, such as before-the-crash.")]
    public void Refuses_what_is_not_there_and_a_name_no_scene_can_have(string what, string why)
    {
        using var project = TempProject.With(("yard", Yard));

        project.RefusesAndChangesNothing($"scene extract yard {what}", why);
    }

    [Fact]
    public void Refuses_a_name_that_something_inside_already_places()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "hut": { "children": { "lost": { "scene": "hut" } } } } }"""));

        project.RefusesAndChangesNothing("scene extract yard hut hut", "hut/lost places a scene hut, which isn't there. The new one would be placed in itself then, which would never end. Pick another name.");
    }

    [Fact]
    public void Refuses_an_entity_with_a_mistake_in_it()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "hut": { "children": { "a": 1 } }, "ok": {} } }"""));

        project.ChangesNothing(commands => Assert.StartsWith("content/scenes/yard.scene has a mistake in hut, on line 1, that has to be fixed first.", commands.Refuses("scene extract yard hut hut")));
    }

    /// <summary>Makes a scene of an entity, and checks that all of the scene it was in is as before with nothing wrong in it.</summary>
    private static string Extracts(TempProject project, string scene, string entity, string made)
    {
        var before = Laid(project, scene);
        string answer = project.Commands().Does($"scene extract {scene} {CommandArguments.Written(entity)} {made}").Text;
        Assert.Equal(before, Laid(project, scene));
        return answer;
    }

    /// <summary>Everything in a scene and what it places, each with its components in one order, by the path the game has for it.</summary>
    internal static SortedDictionary<string, string> Laid(TempProject project, string scene)
    {
        SceneReading? Find(string name) => File.Exists(project.FileOf(name)) ? SceneReader.Read(project.Read(name)) : null;
        var whole = new WholeScene(scene, Find(scene)!.Scene!, Find);
        Assert.Empty(whole.Problems);
        Assert.Empty(whole.Unplaced);
        return new SortedDictionary<string, string>(
            whole.Scene.All.ToDictionary(
                entity => entity.Path.Replace("//", "/"),
                entity => string.Join(' ', entity.Components.OrderBy(component => component.Key, StringComparer.Ordinal).Select(component => $"{component.Key}={Sorted(Whole(component.Value))}"))),
            StringComparer.Ordinal);
    }

    /// <summary>A component as an object, which one written as its main value alone is short for.</summary>
    private static JsonElement Whole(JsonElement component) =>
        component.ValueKind == JsonValueKind.Object ? component : JsonElement.Parse($"{{ \"value\": {JsonValues.Spaced(component)} }}");

    /// <summary>A value with the keys in it in one order.</summary>
    private static string Sorted(JsonElement value) => value.ValueKind == JsonValueKind.Object
        ? JsonValues.Object(value.EnumerateObject().OrderBy(member => member.Name, StringComparer.Ordinal).Select(member => (member.Name, Sorted(member.Value))))
        : JsonValues.Spaced(value);
}
