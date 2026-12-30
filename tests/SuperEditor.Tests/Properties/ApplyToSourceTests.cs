using Super;
using SuperEditor.Commands;

namespace SuperEditor.Tests.Properties;

/// <summary>What's written over a placed scene in the properties: where each value is from, and the button that applies it to that scene.</summary>
public class ApplyToSourceTests
{
    private const string Lamp = """
        { "entities": { "lamp": { "scene": "props/lamp", "transform": { "position": [4, 2, 0] }, "model": { "opacity": 0.5 }, "flame/pointLight": { "range": 9 }, "static": {} } } }
        """;

    [Fact]
    public void Each_component_over_a_placed_scenes_has_a_button_that_applies_it()
    {
        using var host = PropertiesHost.WithComponents(Lamp, "lamp", new NotingRunner());

        host.Click("apply-component:flame/pointLight");
        host.Click("apply-component:model");

        Assert.Equal(
        [
            "scene apply yard lamp flame/pointLight",
            "scene apply yard lamp model",
        ], host.Commands.Lines);

        // The scene it places has no such component, so there's nothing it's written over.
        Assert.True(host.Has("remove-component:static"));
        Assert.False(host.Has("apply-component:static"));

        // Applied, where this lamp stands would move every other one.
        Assert.True(host.Has("remove-component:transform"));
        Assert.False(host.Has("apply-component:transform"));
    }

    [Fact]
    public void One_that_is_only_from_the_placed_scene_or_only_here_has_no_button()
    {
        using var host = PropertiesHost.WithComponents(
            """{ "entities": { "lamp": { "scene": "props/lamp" }, "bulb": { "static": {}, "transform": {} } } }""", "lamp", new NotingRunner());
        Assert.False(host.Has("apply-component:model"));
        Assert.False(host.Has("apply-component:transform"));

        host.Session.Select("bulb");
        host.Run.Ticks(2);
        Assert.False(host.Has("apply-component:static"));
        Assert.False(host.Has("apply-component:transform"));
    }

    [Fact]
    public void Says_why_it_could_not_be_applied_until_another_command_has_run()
    {
        using var host = PropertiesHost.WithComponents(Lamp, "lamp", NotingRunner.Refusing("props/lamp.scene can't be written to."));

        host.Click("apply-component:model");
        Assert.True(host.Has("refused:model"));
        Assert.True(host.Shows("props/lamp.scene can't be written to."));

        host.Commands.Answer = new CommandResult(true, "Done.");
        host.Click("apply-component:model");
        Assert.False(host.Has("refused:model"));
    }

    [Fact]
    public void Says_which_values_are_set_here_and_where_the_rest_is_from()
    {
        using var host = PropertiesHost.WithComponents(Lamp, "lamp", new NotingRunner());

        Assert.True(host.Shows("Set here: Position. Rest from props/lamp."));
        host.ToEnd();
        Assert.True(host.Shows("Set here: Range. Rest from props/lamp."));
        Assert.True(host.Shows("Set here: Opacity. Rest from props/lamp."));
        Assert.False(host.Has("source:static"));
    }

    /// <summary>The note and the buttons come with the first letter, and the field has to stay the same one.</summary>
    [Fact]
    public void A_transform_that_the_placed_scene_gives_takes_every_letter()
    {
        using var host = PropertiesHost.WithComponents("""{ "entities": { "lamp": { "scene": "props/lamp" } } }""", "lamp");
        host.Click("edit:transform.position.x");
        foreach (string letter in new[] { "1", "2" })
        {
            host.Type(letter);
            Assert.True(host.Run.Element("edit:transform.position.x").Focused);
        }

        Assert.Equal("""{ "entities": { "lamp": { "scene": "props/lamp", "transform": { "position": [12, 2, 0] } } } }""", host.Project.Read("yard"));
        Assert.True(host.Has("source:transform"));
    }

    [Fact]
    public void Applying_moves_the_values_into_the_placed_scene_with_one_undo()
    {
        using var host = PropertiesHost.WithComponents(Lamp, "lamp");
        string yard = host.Project.Read("yard");
        string lamp = host.Project.Read("props/lamp");

        host.Click("apply-component:flame/pointLight");
        host.Run.Ticks(20);

        Assert.DoesNotContain("flame/pointLight", host.Project.Read("yard"));
        Assert.Contains("\"range\": 9", host.Project.Read("props/lamp"));
        Assert.False(host.Has("component:flame/pointLight"));

        host.PressWithControl(Key.Z);
        Assert.Equal((yard, lamp), (host.Project.Read("yard"), host.Project.Read("props/lamp")));
    }
}
