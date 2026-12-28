using System.Numerics;
using Super;
using SuperEditor.Commands;

namespace SuperEditor.Tests.Properties;

/// <summary>The form of several selected entities: what they have in common, and one command for all of them.</summary>
public class SeveralEntitiesTests
{
    private const string X = "transform.position.x";

    private const string Doors = """
        "door": { "transform": { "position": [0, 0, 4.5] }, "pointLight": { "color": [1, 1, 1], "range": 6, "falloff": { "start": 0.5 } }, "static": {} }, "lever": { "transform": { "position": [2, 0, 3] }, "pointLight": { "color": [1, 1, 1], "range": 9, "falloff": { "start": 0.5, "curve": 2 } } }, "rules": {}
        """;

    private static string Yard(string entities) => $$"""{ "entities": { {{entities}} } }""";

    /// <summary>The editor with these entities selected, the last of them picked last.</summary>
    private static PropertiesHost Select(string entities, ICommandRunner? commands, params string[] selected)
    {
        var host = PropertiesHost.WithComponents(Yard(entities), null, commands);
        host.Session.SelectSeveral(selected);
        host.Run.Ticks(2);
        return host;
    }

    private static PropertiesHost Noting(string entities, params string[] selected) => Select(entities, new NotingRunner(), selected);

    /// <summary>Whether a part of the panel has this text in it.</summary>
    private static bool Reads(PropertiesHost host, string id, string text)
    {
        var frame = host.Run.FrameOf(id);
        return host.Run.ShownText.Any(shown => shown.Text == text
            && shown.Frame.Middle.Y >= frame.Y && shown.Frame.Middle.Y <= frame.Bottom && shown.Frame.X >= frame.X && shown.Frame.X < frame.Right);
    }

    [Fact]
    public void Says_how_many_are_selected_and_shows_the_components_they_all_have()
    {
        using var host = Noting(Doors, "door", "lever");

        Assert.True(host.Shows("2 entities"));
        Assert.True(host.Shows("door and lever"));
        Assert.True(host.Shows("Only some have: static."));
        Assert.True(host.Has("component:pointLight"));
        Assert.False(host.Has("component:static"));

        host.Session.Pick("lever");
        host.Run.Ticks(2);
        Assert.False(host.Shows("2 entities"));
        Assert.True(host.Has("component:static"));
    }

    [Fact]
    public void Reads_mixed_where_they_differ_and_the_value_where_they_do_not()
    {
        using var host = Noting(Doors, "door", "lever");

        Assert.True(Reads(host, "edit:pointLight.range", "Mixed"));
        Assert.Equal("1", host.Value("pointLight.color.x"));
        Assert.Equal("0.5", host.Value("pointLight.falloff.start"));

        // One has the default and the other writes another value.
        Assert.True(Reads(host, "edit:pointLight.falloff.curve", "Mixed"));

        // Of a position each number is a field of its own.
        Assert.Equal("0", host.Value("transform.position.y"));
        Assert.True(Reads(host, "edit:" + X, "Mixed"));
        Assert.True(Reads(host, "edit:transform.position.z", "Mixed"));
        var field = host.Run.FrameOf("edit:" + X);
        var word = host.Run.ShownText.First(shown => shown.Text == "Mixed" && shown.Frame.Middle.Y > field.Y && shown.Frame.Middle.Y < field.Bottom);
        Assert.True(word.Frame.X >= field.X && word.Frame.Right <= field.Right, $"The word is from {word.Frame.X} to {word.Frame.Right} and its field from {field.X} to {field.Right}.");
        Assert.Equal(["1", "1", "1"], host.Row("scale"));
        Assert.True(host.Has("reset:transform.position"));
        Assert.False(host.Has("reset:transform.scale"));
    }

    [Fact]
    public void An_edit_is_one_command_that_names_them_all()
    {
        using var host = Noting(Doors, "lever", "door");

        host.Enter("pointLight.range", "7");
        host.Click("reset:pointLight.falloff.start");
        host.Click("reset:pointLight.falloff.curve");
        host.Click("remove-component:pointLight");

        Assert.Equal(
        [
            """scene set yard ["door", "lever"] pointLight.range 7""",
            """scene unset yard ["door", "lever"] pointLight.falloff.start""",
            "scene unset yard lever pointLight.falloff.curve",
            """scene unset yard ["door", "lever"] pointLight""",
        ], host.Commands.Lines);
    }

    [Fact]
    public void Changing_one_number_of_a_position_leaves_the_others_each_entity_has()
    {
        using var host = Noting(Doors, "door", "lever");

        host.Enter(X, "5");
        host.Enter("transform.scale.y", "2");
        host.Click("reset:transform.position");

        Assert.Equal(
        [
            """scene arrange yard { "door": { "position": [5, 0, 4.5] }, "lever": { "position": [5, 0, 3] } }""",
            """scene set yard ["door", "lever"] transform.scale [1, 2, 1]""",
            """scene unset yard ["door", "lever"] transform.position""",
        ], host.Commands.Lines);
    }

    [Fact]
    public void Leaving_a_mixed_field_empty_changes_nothing()
    {
        using var host = Noting(Doors, "door", "lever");

        host.Click("edit:" + X);
        host.ClickBeside();
        host.Enter(X, "");
        host.Enter("pointLight.range", "");

        Assert.Empty(host.Commands.Lines);
    }

    [Fact]
    public void The_files_have_every_letter_as_it_is_typed_and_one_undo_takes_them_all_back()
    {
        using var host = Select(Doors, null, "door", "lever");
        string before = host.Project.Read("yard");

        host.Click("edit:" + X);
        foreach (var (letter, now) in new[] { ("-", (string?)null), ("1", "-1"), ("2", "-12"), (".", "-12"), ("5", "-12.5"), ("x", null) })
        {
            host.Type(letter);
            Assert.True(host.Run.Element("edit:" + X).Focused);
            Assert.Equal(now is null ? before : before.Replace("[0, 0, 4.5]", $"[{now}, 0, 4.5]").Replace("[2, 0, 3]", $"[{now}, 0, 3]"), host.Project.Read("yard"));
        }

        host.Press(Key.Backspace);
        host.Press(Key.Enter);
        host.Run.Ticks(20);
        Assert.Contains("[-12.5, 0, 4.5]", host.Project.Read("yard"));
        Assert.Contains("[-12.5, 0, 3]", host.Project.Read("yard"));
        Assert.Equal("-12.5", host.Value(X));

        host.PressWithControl(Key.Z);
        Assert.Equal(before, host.Project.Read("yard"));
        Assert.True(Reads(host, "edit:" + X, "Mixed"));
        Assert.False(host.Game.Commands.Run("undo").Ok);
    }

    [Fact]
    public void Typing_a_field_of_a_component_is_one_undo_too_and_Escape_gives_it_up()
    {
        using var host = Select(Doors, null, "door", "lever");
        string before = host.Project.Read("yard");

        host.Type("pointLight.range", "12");
        Assert.Equal(2, host.Project.Read("yard").Split("\"range\": 12").Length - 1);
        host.Press(Key.Escape);
        Assert.Equal(before, host.Project.Read("yard"));

        host.Enter("pointLight.range", "12");
        Assert.Equal("12", host.Value("pointLight.range"));
        host.PressWithControl(Key.Z);
        Assert.Equal(before, host.Project.Read("yard"));
        Assert.False(host.Game.Commands.Run("undo").Ok);
    }

    /// <summary>A model can be written as its name alone, which has no room for another field.</summary>
    [Fact]
    public void Sets_another_field_of_models_that_are_only_written_as_their_names()
    {
        using var host = Select("""
            "door": { "model": "models/door.glb" }, "crate": { "model": "models/crate.glb" }, "chest": { "model": { "value": "models/chest.glb" } }
            """, null, "door", "crate", "chest");
        string before = host.Project.Read("yard");
        Assert.True(Reads(host, "field:model.value", "Mixed"));

        host.Enter("model.opacity", "0.25");

        Assert.Equal(Yard("""
            "door": { "model": { "value": "models/door.glb", "opacity": 0.25 } }, "crate": { "model": { "value": "models/crate.glb", "opacity": 0.25 } }, "chest": { "model": { "value": "models/chest.glb", "opacity": 0.25 } }
            """), host.Project.Read("yard"));
        Assert.Equal("0.25", host.Value("model.opacity"));

        host.PressWithControl(Key.Z);
        Assert.Equal(before, host.Project.Read("yard"));
        Assert.False(host.Game.Commands.Run("undo").Ok);

        host.Enter("model.value", "models/box.glb");
        Assert.Equal(Yard("""
            "door": { "model": "models/box.glb" }, "crate": { "model": "models/box.glb" }, "chest": { "model": { "value": "models/box.glb" } }
            """), host.Project.Read("yard"));
        host.Click("remove-component:model");
        Assert.DoesNotContain("model", host.Project.Read("yard"));
    }

    [Fact]
    public void Dragging_a_number_shows_it_on_all_of_them_and_sends_it_once_when_let_go()
    {
        using var host = Select(Doors, null, "door", "lever");
        string before = host.Project.Read("yard");

        var start = host.Run.FrameOf("drag:transform.position.y").Middle;
        host.Run.HoldAt(start);
        host.Run.Ticks(3);
        host.Run.MoveTo(start + new Vector2(100f, 0f), ticks: 4);

        Assert.Equal("3", host.Value("transform.position.y"));
        Assert.Equal((new Vector3(0f, 3f, 4.5f), new Vector3(2f, 3f, 3f)), (host.Session.Tried!["door"].Position, host.Session.Tried["lever"].Position));
        Assert.Equal(before, host.Project.Read("yard"));

        host.Run.LetGo();
        host.Run.Ticks(3);
        Assert.Null(host.Session.Tried);
        Assert.Equal(before.Replace("[0, 0, 4.5]", "[0, 3, 4.5]").Replace("[2, 0, 3]", "[2, 3, 3]"), host.Project.Read("yard"));

        host.PressWithControl(Key.Z);
        Assert.Equal(before, host.Project.Read("yard"));
        Assert.False(host.Game.Commands.Run("undo").Ok);
    }

    [Fact]
    public void A_number_that_differs_cannot_be_dragged_as_there_is_none_to_start_from()
    {
        using var host = Noting(Doors, "door", "lever");

        var start = host.Run.FrameOf("drag:" + X).Middle;
        host.Run.HoldAt(start);
        host.Run.Ticks(3);
        host.Run.MoveTo(start + new Vector2(100f, 0f), ticks: 4);
        host.Run.LetGo();
        host.Run.Ticks(3);

        Assert.Null(host.Session.Tried);
        Assert.Empty(host.Commands.Lines);
    }

    [Fact]
    public void What_was_typed_goes_to_the_entities_it_was_typed_for()
    {
        // A field of a component that the placed scene gives waits until it's left.
        using var host = Noting("""
            "left": { "scene": "props/lamp" }, "right": { "scene": "props/lamp" }, "third": { "scene": "props/lamp" }
            """, "left", "right");
        host.Type("model.opacity", "0.5");
        Assert.Empty(host.Commands.Lines);

        host.Session.SelectSeveral(["left", "right", "third"]);
        host.Run.Ticks(3);

        Assert.True(host.Shows("3 entities"));
        Assert.Equal(["""scene set yard ["left", "right"] model.opacity 0.5"""], host.Commands.Lines);
    }

    [Fact]
    public void Adds_a_component_and_a_transform_to_those_that_have_none()
    {
        using var host = Noting(Doors, "door", "lever", "rules");
        Assert.True(host.Shows("Not all of them have a transform."));

        host.Click("add-component");
        host.Click("name:static");
        host.Click("add-transform");
        host.Click("add-component");
        host.Click("name:door");

        Assert.Equal(
        [
            """scene set yard ["lever", "rules"] static {}""",
            "scene set yard rules transform {}",
            """scene set yard ["door", "lever", "rules"] door {}""",
        ], host.Commands.Lines);
    }

    [Fact]
    public void Placed_scenes_give_their_values_as_the_defaults_of_several()
    {
        using var host = Noting("""
            "left": { "scene": "props/lamp", "transform": { "position": [1, 0, 0] } }, "right": { "scene": "props/lamp" }
            """, "left", "right");

        Assert.Equal("models/lamp.glb", host.Value("model.value"));
        Assert.True(host.Shows("From props/lamp"));
        Assert.False(host.Has("remove-component:model"));
        Assert.Equal(["0", "90", "0"], host.Row("rotation"));
        Assert.True(Reads(host, "edit:" + X, "Mixed"));

        host.Enter("transform.position.z", "3");
        host.Click("reset:transform.position");

        Assert.Equal(
        [
            """scene arrange yard { "left": { "position": [1, 0, 3] }, "right": { "position": [0, 2, 3] } }""",
            "scene unset yard left transform.position",
        ], host.Commands.Lines);
    }

    [Fact]
    public void Says_that_a_value_is_mixed_that_only_differs_by_the_scene_it_is_from()
    {
        using var host = Noting("""
            "left": { "scene": "props/lamp" }, "right": { "scene": "props/tall" }
            """);
        host.Project.Write("props/tall", """{ "entities": { "post": { "model": { "value": "models/lamp.glb", "opacity": 0.5 } } } }""");
        host.Run.Ticks(130);
        host.Session.Reload();
        host.Session.SelectSeveral(["left", "right"]);
        host.Run.Ticks(2);

        Assert.Equal("models/lamp.glb", host.Value("model.value"));
        Assert.True(Reads(host, "edit:model.opacity", "Mixed"));
    }

    [Fact]
    public void Says_why_an_edit_of_several_was_refused()
    {
        using var host = Noting(Doors, "door", "lever");
        host.Commands.Answer = new CommandResult(false, "yard.scene can't be written to.");

        host.Enter(X, "5");

        Assert.True(host.Has("refused:transform.position"));
        Assert.True(host.Shows("yard.scene can't be written to."));
    }

    [Fact]
    public void Lists_a_component_that_the_schema_does_not_know()
    {
        using var host = Noting("""
            "one": { "odd": 1, "same": 2 }, "two": { "odd": 3, "same": 2 }
            """, "one", "two");

        Assert.True(Reads(host, "component:odd", "Mixed"));
        Assert.True(Reads(host, "component:same", "2"));
        host.Click("remove-component:odd");
        Assert.Equal(["""scene unset yard ["one", "two"] odd"""], host.Commands.Lines);
    }
}
