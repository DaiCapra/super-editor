using SuperEditor.Files;

namespace SuperEditor.Tests.Commands;

/// <summary>Taking something out of a placed scene in one place, and putting it back.</summary>
public class SceneTakeOutTests
{
    private static TempProject Yard(string entities) => TempProject.YardWithLamp($"{{ \"entities\": {{ {entities} }} }}\n");

    [Fact]
    public void Takes_out_an_entity_with_what_was_changed_in_it_and_one_undo_brings_that_back()
    {
        using var project = TempProject.YardWithLamp("""
            {
              "entities": {
                "left": {
                  "scene": "props/lamp",
                  // Brighter here.
                  "flame/pointLight": { "range": 9 },
                  "transform": {},
                  "flame/transform": { "scale": 2 }, // and bigger
                  "children": { "moth": { "near": "left/flame" } },
                },
                "right": { "scene": "props/lamp" },
              },
            }
            """);
        string before = project.Read("yard");
        string lamp = project.Read("props/lamp");
        var commands = project.Commands();

        Assert.Equal(
            "yard: flame is taken out of left. What was changed in it there is gone too: flame/pointLight and flame/transform. left/moth near still names it.",
            commands.Does("scene take-out yard left flame").Text);

        var session = project.Open();
        Assert.Empty(session.Problems);
        Assert.Equal(["transform", "flame"], session.Scene!.Find("left")!.Components.Keys);
        Assert.Null(session.Whole!.Scene.Find("left//flame"));
        Assert.NotNull(session.Whole.Scene.Find("right//flame"));
        Assert.Equal(lamp, project.Read("props/lamp"));

        commands.Does("undo");
        Assert.Equal(before, project.Read("yard"));
    }

    [Fact]
    public void Takes_out_a_component_and_scene_unset_puts_it_back()
    {
        using var project = Yard("""
            "left": { "scene": "props/lamp" }
            """);
        string before = project.Read("yard");
        var commands = project.Commands();

        Assert.Equal("yard: flame/pointLight is taken out of left.", commands.Does("scene take-out yard left flame/pointLight").Text);
        commands.Does("scene take-out yard left model");
        var whole = project.Open().Whole!;
        Assert.Equal(["transform"], whole.Scene.Find("left//flame")!.Components.Keys);
        Assert.False(whole.Scene.Find("left")!.HasModel);

        commands.Does("scene unset yard left model");
        commands.Does("scene unset yard left flame/pointLight");
        Assert.Equal(before, project.Read("yard"));
    }

    [Fact]
    public void Takes_out_a_component_that_is_changed_here_and_says_so()
    {
        using var project = Yard("""
            "left": { "scene": "props/lamp", "flame/pointLight": { "range": 9 } }
            """);

        Assert.Equal(
            "yard: flame/pointLight is taken out of left. What was changed in it there is gone too: flame/pointLight.",
            project.Commands().Does("scene take-out yard left flame/pointLight").Text);
        Assert.Equal("""{ "entities": { "left": { "scene": "props/lamp", "flame/pointLight": null } } }""", project.Read("yard").TrimEnd());
    }

    [Theory]
    [InlineData("post flame", "yard: post places no scene, so there's nothing to take out of it. scene remove removes an entity of yard itself, and scene unset a component.")]
    [InlineData("left wick", "yard: left places props/lamp, which has no entity or component wick.")]
    [InlineData("left flame/static", "yard: left places props/lamp, which has no entity or component flame/static. It's only written here, and scene unset removes it.")]
    [InlineData("left scene", "yard: left places props/lamp, which has no entity or component scene.")]
    [InlineData("left moth", "yard: left places props/lamp, which has no entity or component moth.")]
    [InlineData("dark flame", "yard: flame is taken out of dark already.")]
    [InlineData("dark flame/pointLight", "yard: flame is taken out of dark already.")]
    [InlineData("lost flame", "yard: lost places props/gone, which can't be read, so there's no telling what's in it.")]
    [InlineData("left flame//x", "flame//x isn't an entity's path, which is names with a slash between them, such as door/handle.")]
    public void Refuses_what_is_not_in_the_placed_scene(string what, string why)
    {
        using var project = Yard("""
            "post": { "flame": {} },
            "left": { "scene": "props/lamp", "flame/static": {}, "children": { "moth": {} } },
            "dark": { "scene": "props/lamp", "flame": null },
            "lost": { "scene": "props/gone" }
            """);

        project.RefusesAndChangesNothing($"scene take-out yard {what}", why);
    }

    [Fact]
    public void Reaches_into_a_scene_that_the_placed_one_places()
    {
        using var project = Yard("""
            "hall": { "scene": "props/hall" }
            """);
        project.Write("props/hall", """{ "entities": { "one": { "scene": "props/lamp" }, "two": { "scene": "props/lamp", "flame/pointLight": null }, "three": { "scene": "props/lamp", "flame": null } } }""");
        var commands = project.Commands();

        commands.Does("scene take-out yard hall one/flame");

        // What the hall takes out itself isn't there to take out, or to put back.
        Assert.Contains("which has no entity or component two/flame/pointLight", commands.Refuses("scene take-out yard hall two/flame/pointLight"));
        var whole = project.Open().Whole!;
        Assert.Equal(["hall//one//flame"], whole.TakenOut("hall//one").Select(entity => entity.Path));
        Assert.NotNull(whole.Scene.Find("hall//two//flame"));
        Assert.Null(whole.Scene.Find("hall//three//flame"));
        Assert.Empty(whole.TakenOut("hall//three"));
    }

    /// <summary>An entity's name can have a dot or a space in it, which go between other things in a command.</summary>
    [Fact]
    public void Names_with_dots_and_spaces_can_be_changed_taken_out_and_put_back()
    {
        using var project = Yard("""
            "left": { "scene": "props/row" }
            """);
        project.Write("props/row", """{ "entities": { "lamp.001": { "light": { "range": 1 } }, "big lamp": { "light": { "range": 2 } } } }""");
        string before = project.Read("yard");
        var commands = project.Commands();

        commands.Does("scene set yard left lamp.001/light.range 5");
        commands.Does("scene set yard left \"big lamp/light.range\" 6");
        var whole = project.Open().Whole!;
        Assert.Equal("""{ "range": 5 }""", JsonValues.Spaced(whole.Scene.Find("left//lamp.001")!.Components["light"]));
        Assert.Equal("""{ "range": 6 }""", JsonValues.Spaced(whole.Scene.Find("left//big lamp")!.Components["light"]));

        commands.Does("scene unset yard left \"big lamp/light\"");
        commands.Does("scene take-out yard left lamp.001");
        Assert.Equal(["left//lamp.001"], project.Open().Whole!.TakenOut("left").Select(entity => entity.Path));
        commands.Does("scene unset yard left lamp.001");
        Assert.Equal(before, project.Read("yard"));
    }
}
