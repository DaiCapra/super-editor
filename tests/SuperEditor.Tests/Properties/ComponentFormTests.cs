using Super;
using SuperEditor.Commands;
using SuperEditor.Records;

namespace SuperEditor.Tests.Properties;

/// <summary>The forms of an entity's components, by the schema that the game writes for its scenes.</summary>
public class ComponentFormTests
{
    private static string Yard(string entities) => $$"""{ "entities": { {{entities}} } }""";

    private static PropertiesHost Noting(string entities, string selected) => PropertiesHost.WithComponents(Yard(entities), selected, new NotingRunner());

    [Fact]
    public void Shows_a_form_for_each_component_and_writes_what_is_typed()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "bulb": { "pointLight": { "color": [1, 0.5, 0], "range": 6 }, "static": {} }
            """), "bulb");
        string before = host.Project.Read("yard");
        Assert.True(host.Has("component:pointLight"));
        Assert.True(host.Has("component:static"));
        Assert.False(host.Shows("Other components"));
        Assert.Equal("0.5", host.Value("pointLight.color.y"));

        host.Enter("pointLight.range", "9");
        host.Enter("pointLight.color.x", "0.25");
        host.Click("edit:pointLight.shadows");
        host.Click("add:pointLight.falloff");
        host.Enter("pointLight.falloff.curve", "2");

        Assert.Equal(
            Yard("""
            "bulb": { "pointLight": { "color": [0.25, 0.5, 0], "range": 9, "shadows": true, "falloff": { "curve": 2 } }, "static": {} }
            """),
            host.Project.Read("yard"));

        for (int i = 0; i < 5; i++)
        {
            host.PressWithControl(Key.Z);
        }

        Assert.Equal(before, host.Project.Read("yard"));
        Assert.Equal("6", host.Value("pointLight.range"));
    }

    [Fact]
    public void Writes_a_component_that_is_only_its_main_value_as_an_object_once_it_gets_another_field()
    {
        using var host = Noting("""
            "crate": { "model": "models/crate.glb" }, "chest": { "model": { "value": "models/chest.glb", "opacity": 0.5 } }
            """, "crate");
        Assert.Equal("models/crate.glb", host.Value("model.value"));

        host.Enter("model.value", "models/box.glb");
        host.Enter("model.opacity", "0.5");
        host.Click("add:model.range");

        host.Session.Select("chest");
        host.Run.Ticks(2);
        host.Enter("model.value", "models/box.glb");
        host.Click("reset:model.opacity");

        Assert.Equal(
        [
            "scene set yard crate model \"models/box.glb\"",
            """scene set yard crate model { "value": "models/crate.glb", "opacity": 0.5 }""",
            """scene set yard crate model { "value": "models/crate.glb", "range": {} }""",
            "scene set yard chest model.value \"models/box.glb\"",
            "scene unset yard chest model.opacity",
        ], host.Commands.Lines);
    }

    [Fact]
    public void Shows_what_a_placed_scene_gives_as_the_defaults_and_writes_only_what_differs()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "lamp": { "scene": "props/lamp", "flame/pointLight": { "falloff": { "curve": 3 } } }
            """), "lamp");

        // The light inside has a color and a range already, so neither has to be set here.
        Assert.Equal("6", host.Value("flame/pointLight.range"));
        Assert.Equal("0.6", host.Value("flame/pointLight.color.y"));
        Assert.Equal("0.85", host.Value("flame/pointLight.falloff.start"));
        Assert.Equal("3", host.Value("flame/pointLight.falloff.curve"));
        Assert.False(host.Shows("This has no default, so it has to be set."));
        Assert.True(host.Has("given:model"));
        Assert.True(host.Shows("From props/lamp"));
        Assert.Equal("models/lamp.glb", host.Value("model.value"));
        Assert.False(host.Has("remove-component:model"));

        host.Enter("flame/pointLight.range", "9");
        host.ToEnd();
        host.Enter("model.value", "models/tall.glb");
        host.Run.Ticks(20);

        Assert.Equal(
            Yard("""
            "lamp": { "scene": "props/lamp", "flame/pointLight": { "falloff": { "curve": 3 }, "range": 9 }, "model": "models/tall.glb" }
            """),
            host.Project.Read("yard"));
        Assert.True(host.Has("component:model"));
        Assert.False(host.Has("given:model"));

        // Without what's written over it, the light is the placed scene's again.
        host.Click("reset:flame/pointLight.range");
        Assert.Equal("6", host.Value("flame/pointLight.range"));
        host.Click("remove-component:model");
        Assert.Equal("models/lamp.glb", host.Value("model.value"));
        Assert.True(host.Has("given:model"));
    }

    [Fact]
    public void Shows_an_object_from_a_placed_scene_with_only_the_changed_field_as_set()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "lamp": { "scene": "props/lamp" }
            """), null);
        host.Project.Write("props/lamp", """{ "entities": { "post": { "pointLight": { "color": [1, 1, 1], "range": 5, "falloff": { "start": 0.1, "curve": 4 } } } } }""");
        host.Run.Ticks(40);
        host.Session.Select("lamp");
        host.Run.Ticks(2);
        Assert.Equal("0.1", host.Value("pointLight.falloff.start"));
        Assert.False(host.Has("reset:pointLight.falloff.start"));

        host.Enter("pointLight.falloff.start", "0.2");

        Assert.Equal(Yard("""
            "lamp": { "scene": "props/lamp", "pointLight": { "falloff": { "start": 0.2 } } }
            """), host.Project.Read("yard"));
        Assert.Equal("4", host.Value("pointLight.falloff.curve"));
        Assert.True(host.Has("reset:pointLight.falloff.start"));
        Assert.False(host.Has("reset:pointLight.falloff.curve"));
    }

    [Fact]
    public void Adds_a_component_with_what_it_has_to_have_and_removes_it_again()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "bulb": { "static": {} }
            """), "bulb");
        string before = host.Project.Read("yard");

        host.Click("add-component");
        Assert.True(host.Run.Element("name-search").Focused);
        Assert.True(host.Has("name:model"));

        // One that's there already, and the transform with its own button, aren't in the list. Neither is one there's no form for.
        Assert.False(host.Has("name:static"));
        Assert.False(host.Has("name:transform"));
        Assert.False(host.Has("name:labels"));
        host.Type("light");
        host.Press(Key.Enter);

        Assert.False(host.Has("name-search"));
        Assert.Equal(Yard("""
            "bulb": { "static": {}, "pointLight": { "color": [0, 0, 0], "range": 0 } }
            """), host.Project.Read("yard"));
        Assert.Equal("0", host.Value("pointLight.range"));

        host.Click("remove-component:pointLight");
        Assert.Equal(before, host.Project.Read("yard"));
        Assert.False(host.Has("component:pointLight"));

        host.PressWithControl(Key.Z);
        Assert.True(host.Has("component:pointLight"));
    }

    [Fact]
    public void Leaves_out_a_name_that_only_a_person_can_say_and_asks_for_it()
    {
        using var host = Noting("""
            "crate": {}, "chest": { "model": {} }
            """, "crate");
        host.Click("add-component");
        host.Click("name:model");
        host.Click("add-component");
        host.Click("name:emitter");
        Assert.Equal(["scene set yard crate model {}", "scene set yard crate emitter { \"every\": 0 }"], host.Commands.Lines);

        host.Session.Select("chest");
        host.Run.Ticks(2);
        Assert.True(host.Shows("This has no default, so it has to be set."));

        // Folded away, the component itself says that something is missing.
        host.Click("fold:model");
        Assert.False(host.Has("edit:model.value"));
        Assert.True(host.Shows("Something in here has to be set."));
        host.Click("fold:model");
        Assert.True(host.Has("edit:model.value"));
    }

    [Fact]
    public void Picks_the_entities_scenes_models_and_sounds_that_a_component_can_name()
    {
        using var host = Noting("""
            "lever": { "opens": "lever", "model": "a.glb", "sound": { "clip": "" }, "door": {} }, "gate": { "children": { "bolt": {} } }
            """, "lever");
        host.Project.WriteFile("content/models/gate.glb", "");
        host.Project.WriteFile("content/sounds/creak.ogg", "");

        Pick("opens.value", "gate/bolt");
        Pick("model.value", "models/gate.glb");
        Pick("sound.clip", "sounds/creak.ogg");
        Pick("door.leadsTo", "props/torch");

        Assert.Equal(
        [
            "scene set yard lever opens \"gate/bolt\"",
            "scene set yard lever model \"models/gate.glb\"",
            "scene set yard lever sound.clip \"sounds/creak.ogg\"",
            "scene set yard lever door.leadsTo \"props/torch\"",
        ], host.Commands.Lines);

        void Pick(string field, string name)
        {
            host.Click("pick:" + field);
            host.Click("name:" + name);
        }
    }

    [Fact]
    public void Shows_what_is_taken_out_of_a_placed_scene_and_puts_it_back()
    {
        using var host = Noting("""
            "lamp": { "scene": "props/lamp", "flame": null, "model": null }
            """, "lamp");

        Assert.True(host.Shows("Taken out of props/lamp"));
        Assert.True(host.Has("taken-out:flame"));
        Assert.False(host.Has("given:model"));
        host.Click("remove-component:model");

        Assert.Equal(["scene unset yard lamp model"], host.Commands.Lines);
    }

    [Fact]
    public void Begins_a_change_inside_a_placed_scene_with_its_values_as_the_defaults()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "lamp": { "scene": "props/lamp" }, "crate": {}
            """), "lamp");
        host.Click("change-inside");
        Assert.True(host.Has("name:flame/transform"));

        // The lamp's own model has its form already.
        Assert.False(host.Has("name:model"));
        host.Click("name:flame/pointLight");

        Assert.Equal("6", host.Value("flame/pointLight.range"));
        Assert.False(host.Has("reset:flame/pointLight.range"));
        Assert.False(host.Shows("This has no default, so it has to be set."));
        host.Enter("flame/pointLight.range", "9");
        Assert.Equal(Yard("""
            "lamp": { "scene": "props/lamp", "flame/pointLight": { "range": 9 } }, "crate": {}
            """), host.Project.Read("yard"));

        // What's changed already isn't in the list again.
        host.Click("change-inside");
        Assert.False(host.Has("name:flame/pointLight"));
        Assert.True(host.Has("name:flame/transform"));
        host.Press(Key.Escape);

        // Only an entity that places a scene has something inside.
        host.Session.Select("crate");
        host.Run.Ticks(2);
        Assert.False(host.Has("change-inside"));
        Assert.False(host.Has("take-out"));
    }

    [Fact]
    public void Takes_things_out_of_a_placed_scene_and_puts_them_back()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "lamp": { "scene": "props/lamp", "static": {}, "flame/static": {}, "flame/pointLight": { "range": 9 } }
            """), "lamp");
        string before = host.Project.Read("yard");
        host.Click("take-out");
        Assert.True(host.Has("name:flame"));
        Assert.True(host.Has("name:flame/pointLight"));
        Assert.True(host.Has("name:transform"));

        // What's only written here has a cross of its own.
        Assert.False(host.Has("name:static"));
        Assert.False(host.Has("name:flame/static"));
        host.Click("name:model");
        Assert.True(host.Has("taken-out:model"));
        Assert.False(host.Has("given:model"));

        host.Click("take-out");
        Assert.False(host.Has("name:model"));
        host.Click("name:transform");
        Assert.True(host.Has("taken-out:transform"));
        Assert.False(host.Has("edit:transform.position.x"));

        host.Click("take-out");
        host.Click("name:flame");
        Assert.Equal(Yard("""
            "lamp": { "scene": "props/lamp", "static": {}, "model": null, "transform": null, "flame": null }
            """), host.Project.Read("yard"));
        Assert.False(host.Has("component:flame/pointLight"));

        host.Click("remove-component:transform");
        Assert.Equal("2", host.Value("transform.position.y"));
        host.Click("remove-component:flame");
        host.Click("remove-component:model");
        Assert.Equal(Yard("""
            "lamp": { "scene": "props/lamp", "static": {} }
            """), host.Project.Read("yard"));

        for (int i = 0; i < 6; i++)
        {
            host.PressWithControl(Key.Z);
        }

        Assert.Equal(before, host.Project.Read("yard"));
    }

    [Fact]
    public void Changes_an_entity_with_a_dot_or_a_space_in_its_name()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "row": { "scene": "row" }
            """), null);
        host.Project.Write("row", """{ "entities": { "bulb.001": { "pointLight": { "color": [1, 1, 1], "range": 5 } }, "big bulb": { "model": "a.glb" } } }""");
        host.Run.Ticks(40);
        host.Session.Select("row");
        host.Run.Ticks(2);

        host.Click("change-inside");
        host.Click("name:bulb.001/pointLight");
        host.Enter("bulb.001/pointLight.range", "7");
        host.Click("change-inside");
        host.Click("name:big bulb/model");
        host.ToEnd();
        host.Enter("big bulb/model.opacity", "0.5");

        Assert.Equal(Yard("""
            "row": { "scene": "row", "bulb.001/pointLight": { "range": 7 }, "big bulb/model": { "opacity": 0.5 } }
            """), host.Project.Read("yard"));
        Assert.Equal("7", host.Value("bulb.001/pointLight.range"));
    }

    [Fact]
    public void Shows_a_component_that_the_schema_says_nothing_of_as_the_file_has_it()
    {
        using var host = Noting("""
            "sign": { "labels": { "en": "Hi" }, "mystery": 4, "pointLight": true, "static": {} }
            """, "sign");

        Assert.True(host.Shows("Other components"));
        Assert.True(host.Shows("{\"en\":\"Hi\"}"));
        Assert.True(host.Shows("4"));

        // A light that isn't an object has no field to show that in.
        Assert.True(host.Shows("true"));
        Assert.False(host.Has("edit:pointLight.range"));

        host.Click("remove-component:mystery");
        Assert.Equal(["scene unset yard sign mystery"], host.Commands.Lines);
    }

    [Fact]
    public void Says_why_there_are_no_fields_and_has_them_once_the_game_has_written_its_schema()
    {
        using var host = PropertiesHost.Noting("crate");
        Assert.True(Says("there's no content/.schemas/scenes.schema.json"));
        Assert.False(host.Has("add-component"));
        Assert.False(host.Has("edit:model.value"));

        host.Project.WriteFile(PropertiesHost.SchemaFile, "{ nonsense");
        host.Run.Ticks(20);
        Assert.True(Says("can't be read"));

        host.Project.WriteFile(PropertiesHost.SchemaFile, PropertiesHost.Schema);
        host.Run.Ticks(20);
        Assert.False(host.Has("components-note"));
        Assert.True(host.Has("add-component"));
        Assert.Equal("models/crate.glb", host.Value("model.value"));

        bool Says(string words) => host.Run.ShownText.Any(shown => shown.Text.Contains(words));
    }

    [Fact]
    public void Keeps_the_keys_typed_in_a_field_from_the_scene_and_gives_up_on_Escape()
    {
        using var host = Noting("""
            "bulb": { "pointLight": { "color": [1, 1, 1], "range": 6 } }
            """, "bulb");

        host.Type("pointLight.range", "12");
        host.Press(Key.Delete);
        Assert.Equal(["scene set yard bulb pointLight.range 12"], host.Commands.Lines);

        host.Press(Key.Escape);
        Assert.Equal("6", host.Value("pointLight.range"));
        Assert.Empty(host.Commands.Lines);
    }

    /// <summary>Its form is another one once the entity's file has the component, which would take the keyboard from the field.</summary>
    [Fact]
    public void Waits_with_a_component_of_a_placed_scene_until_its_field_is_left()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "torch": { "scene": "props/lamp" }
            """), "torch", new NotingRunner());
        string field = GivenNumber(host);

        host.Type(field, "12");
        Assert.Empty(host.Commands.Lines);
        host.ClickBeside();

        Assert.Equal([$"scene set yard torch {field} 12"], host.Commands.Lines);
    }

    /// <summary>A number of a component that the entity has from the scene it places.</summary>
    private static string GivenNumber(PropertiesHost host) =>
        new[] { "model.opacity", "pointLight.range" }.First(field => host.Has("edit:" + field));

    [Fact]
    public void Gives_up_what_was_typed_in_a_component_that_is_removed_and_says_why_one_could_not_be()
    {
        using var host = Noting("""
            "bulb": { "pointLight": { "color": [1, 1, 1], "range": 6 } }
            """, "bulb");
        host.Commands.Answer = new CommandResult(false, "yard.scene can't be written to.");

        host.Type("pointLight.color.x", "0");
        host.ClickBeside();
        host.Commands.Lines.Clear();
        host.Click("remove-component:pointLight");

        Assert.Equal(["scene unset yard bulb pointLight"], host.Commands.Lines);
        Assert.True(host.Shows("yard.scene can't be written to."));
    }

    /// <summary>The sample's schema has all of Super's own components, so each of them has to have a form that can be laid out.</summary>
    [Fact]
    public void Has_a_form_for_every_component_that_Super_writes()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "thing": {}
            """), "thing", schema: File.ReadAllText(Path.Combine(Repository.Sample, PropertiesHost.SchemaFile)));
        host.Click("add-component");
        host.Press(Key.Escape);
        string[] names = [.. FieldSchema.Read(host.Project.ReadFile(PropertiesHost.SchemaFile)).Definitions("components").Select(schema => schema.Name).Where(name => name != "transform")];
        Assert.True(names.Length > 45);

        foreach (string name in names)
        {
            host.Project.Write("yard", Yard($$"""
                "thing": { "{{name}}": {} }
                """));
            host.Run.Ticks(16);
            Assert.True(host.Has("component:" + name), name);
            Assert.False(host.Shows("Other components"), name);
        }
    }
}
