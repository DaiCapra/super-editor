using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

/// <summary>One value of several entities at once, and a component that has only its main value written.</summary>
public class SceneSeveralValuesTests() : ProjectTests(TempProject.YardWithLamp(Yard))
{
    private const string Yard = """
        {
          "entities": {
            "crate": { "model": "crate.glb" }, // of wood
            "door": { "model": { "value": "door.glb", "opacity": 1 } },
            "lamp": { "scene": "props/lamp", "model": "tall.glb" },
            "zone": {},
          },
        }

        """;

    [Fact]
    public void Sets_a_value_in_every_entity_of_a_list_with_one_undo()
    {
        var commands = Project.Commands();

        Assert.Equal("yard: transform.scale is 2 in 2 entities.", commands.Does("""scene set yard ["crate", "zone"] transform.scale 2""").Text);
        Assert.Equal("yard: transform.scale is 2 in 3 entities, 2 of which had that already.", commands.Does("""scene set yard ["crate","zone","door"] transform.scale 2""").Text);
        Assert.Equal("yard: transform.scale is no longer set in 2 entities.", commands.Does("""scene unset yard ["crate","lamp","door"] transform.scale""").Text);
        commands.Does("undo");
        commands.Does("undo");
        commands.Does("undo");

        Assert.Equal(Yard, Project.Read("yard"));
    }

    [Theory]
    [InlineData("""scene set yard ["crate","crite"] transform.scale 2""", "yard has no entity crite. At its top it has crate, door, lamp and zone.")]
    [InlineData("""scene unset yard ["crate","zone"] transform.scale""", "yard: transform.scale isn't set in any of them, so there's nothing to remove.")]
    [InlineData("""scene set yard ["lamp","crate"] flame/pointLight.range 2""", "yard: crate places no scene, so there's no flame in it to change. An entity of yard itself is named by its path.")]
    public void Refuses_a_list_as_a_whole(string command, string why) => Project.RefusesAndChangesNothing(command, why);

    [Fact]
    public void Another_field_beside_a_main_value_written_alone_widens_each()
    {
        var commands = Project.Commands();

        commands.Does("""scene set yard ["crate","door","lamp"] model.opacity 0.5""");
        commands.Does("scene set yard crate model.tint.color [1, 0, 0]");

        Assert.Equal(
            Yard.Replace("\"crate.glb\"", """{ "value": "crate.glb", "opacity": 0.5, "tint": { "color": [1, 0, 0] } }""")
                .Replace("\"opacity\": 1", "\"opacity\": 0.5")
                .Replace("\"tall.glb\"", """{ "value": "tall.glb", "opacity": 0.5 }"""),
            Project.Read("yard"));
        commands.Does("undo");
        commands.Does("undo");
        Assert.Equal(Yard, Project.Read("yard"));
    }

    [Fact]
    public void Typing_a_number_for_two_entities_with_other_models_is_one_undo()
    {
        var commands = Project.Commands();
        const string Set = """scene set yard ["crate","lamp"] model.opacity """;

        commands.Does(Set + "1");
        Assert.True(commands.Instead(Set + "12").Ok);
        Assert.True(commands.Instead(Set + "12.5").Ok);

        Assert.Equal(
            Yard.Replace("\"crate.glb\"", """{ "value": "crate.glb", "opacity": 12.5 }""").Replace("\"tall.glb\"", """{ "value": "tall.glb", "opacity": 12.5 }"""),
            Project.Read("yard"));
        Assert.Single(Project.Entries());

        commands.Does("undo");
        Assert.Equal(Yard, Project.Read("yard"));
        commands.Does("redo");
        Assert.Contains("""{ "value": "tall.glb", "opacity": 12.5 }""", Project.Read("yard"));
    }

    [Fact]
    public void What_was_typed_for_several_can_be_taken_back_whole()
    {
        var commands = Project.Commands();
        commands.Does("""scene set yard ["crate","lamp"] model.opacity 1""");

        Assert.True(commands.Instead(null).Ok);

        Assert.Equal(Yard, Project.Read("yard"));
        Assert.Empty(Project.Entries());
    }

    [Fact]
    public void A_field_deeper_in_widens_too()
    {
        Project.Commands().Does("scene set yard crate model.tint.color [1, 0, 0]");

        Assert.Contains("""{ "value": "crate.glb", "tint": { "color": [1, 0, 0] } }""", Project.Read("yard"));
    }

    [Fact]
    public void The_main_value_stays_written_alone()
    {
        Project.Commands().Does("""scene set yard ["crate","door"] model.value "box.glb" """);

        Assert.Equal(Yard.Replace("crate.glb", "box.glb").Replace("door.glb", "box.glb"), Project.Read("yard"));
    }

    [Fact]
    public void Widens_inside_a_placed_scene_and_takes_the_main_value_out_again()
    {
        string before = Project.Read("yard");
        var commands = Project.Commands();
        commands.Does("scene set yard lamp flame/pointLight 3");
        commands.Does("scene set yard lamp flame/pointLight.range 9");
        Assert.Contains("""  "flame/pointLight": { "value": 3, "range": 9 }""".TrimStart(), Project.Read("yard"));
        commands.Does("undo");

        // Without it, the lamp's own comes back.
        commands.Does("scene unset yard lamp flame/pointLight.value");
        Assert.Equal(before, Project.Read("yard"));
        commands.Does("scene unset yard lamp model.value");
        Assert.DoesNotContain("tall.glb", Project.Read("yard"));
    }

    [Theory]
    [InlineData("scene unset yard crate model.value", "yard: crate model.value is all that model has, so there would be nothing left of it. scene unset yard crate model removes the component.")]
    [InlineData("scene unset yard crate model.opacity", "yard: crate model.opacity isn't set, so there's nothing to remove.")]
    [InlineData("scene set yard crate model.value.x 1", "entities.crate.model in content/scenes/yard.scene isn't an object, so there's no value in it. Set it as a whole.")]
    public void Refuses_what_would_leave_nothing_or_can_not_be_there(string command, string why) => Project.RefusesAndChangesNothing(command, why);

    [Fact]
    public void An_entity_whose_name_starts_like_a_list_is_written_in_quotes()
    {
        Assert.Equal("\"[old]\"", CommandArguments.Written("[old]"));

        Project.Commands().Does("""scene add yard "[old]" {}""");
        Project.Commands().Does("""scene set yard "[old]" sound "a.ogg" """);

        Assert.True(Project.Open().Scene!.Find("[old]")!.Has("sound"));
    }
}
