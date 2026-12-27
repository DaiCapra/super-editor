using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.Properties;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Properties;

/// <summary>The components that Super adds by itself, in the form of an entity.</summary>
public class AddedComponentTests
{
    /// <summary>The components of the usual schema with a rig and its camera among them.</summary>
    private static readonly string WithRig = PropertiesHost.Schema.Replace("\"static\":", """
        "onRig": { "type": "object", "properties": { "speed": { "type": "number", "default": 1 } } },
        "camera": {
          "type": "object",
          "properties": {
            "position": { "type": "array", "items": { "type": "number" }, "minItems": 3, "maxItems": 3 },
            "target": { "type": "array", "items": { "type": "number" }, "minItems": 3, "maxItems": 3 },
            "fieldOfView": { "type": "number", "default": 45 }
          },
          "required": ["position", "target"]
        },
        "static":
        """);

    private static string Yard(string entities) => $$"""{ "entities": { {{entities}} } }""";

    [Fact]
    public void A_model_with_no_transform_shows_the_one_that_Super_adds_and_writes_it_once_it_is_changed()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "crate": { "model": "models/crate.glb" }
            """), "crate");
        string before = host.Project.Read("yard");

        Assert.False(host.Has("add-transform"));
        Assert.True(host.Shows("Added automatically"));
        Assert.False(host.Has("remove-component:transform"));
        Assert.Equal(["0", "0", "0"], host.Row("position"));
        Assert.Equal(["1", "1", "1"], host.Row("scale"));

        // Entering the number it has already is no change.
        host.Enter("transform.position.x", "0");
        Assert.Equal(before, host.Project.Read("yard"));

        // The field keeps the keyboard, though the file has the transform from the first letter on.
        host.Click("edit:transform.position.x");
        foreach (string letter in new[] { "1", "2", ".", "5" })
        {
            host.Type(letter);
            Assert.True(host.Run.Element("edit:transform.position.x").Focused);
        }

        host.ClickBeside();
        host.Run.Ticks(20);

        Assert.Equal(Yard("""
            "crate": { "model": "models/crate.glb", "transform": { "position": [12.5, 0, 0] } }
            """), host.Project.Read("yard"));
        Assert.False(host.Shows("Added automatically"));
        Assert.True(host.Has("remove-component:transform"));

        host.PressWithControl(Key.Z);
        Assert.Equal(before, host.Project.Read("yard"));
        Assert.True(host.Shows("Added automatically"));
    }

    [Fact]
    public void A_camera_that_is_added_looks_ahead_and_not_at_the_point_it_is_at()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "eye": { "transform": {} }
            """), "eye", new NotingRunner(), WithRig);

        host.Click("add-component");
        host.Click("name:camera");

        Assert.Equal(["""scene set yard eye camera { "position": [0, 0, 0], "target": [0, 0, -5] }"""], host.Commands.Lines);
    }

    [Fact]
    public void A_component_that_must_have_values_is_written_with_the_ones_Super_adds_it_with()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "eye": { "onRig": {} }
            """), "eye", new NotingRunner(), WithRig);

        Assert.True(host.Has("added:camera"));
        Assert.Equal("5", host.Value("camera.position.y"));
        Assert.False(host.Shows("This has no default, so it has to be set."));

        host.Enter("camera.fieldOfView", "60");
        host.Enter("camera.position.y", "2");

        Assert.Equal(
        [
            """scene set yard eye camera { "position": [0, 5, 8], "target": [0, 0, 0], "fieldOfView": 60 }""",
            """scene set yard eye camera { "target": [0, 0, 0], "position": [0, 2, 8] }""",
        ], host.Commands.Lines);

        // It's there already, so it's not among the ones to add.
        host.Click("add-component");
        Assert.True(host.Has("name:static"));
        Assert.False(host.Has("name:camera"));
    }

    [Fact]
    public void An_entity_with_nothing_that_needs_a_transform_is_still_offered_one()
    {
        using var host = PropertiesHost.WithComponents(Yard("""
            "bulb": { "static": {} }, "crate": { "model": "models/crate.glb" }
            """), "bulb");
        Assert.True(host.Has("add-transform"));

        // Among several, one that gets its transform from Super has one.
        host.Session.SelectSeveral(["bulb", "crate"]);
        host.Run.Ticks(2);
        Assert.True(host.Shows("Not all of them have a transform."));
        host.Click("add-transform");
        Assert.Equal(Yard("""
            "bulb": { "static": {}, "transform": {} }, "crate": { "model": "models/crate.glb" }
            """), host.Project.Read("yard"));
    }

    /// <summary>The table is the editor's own, as no schema says any of this, so the engine it's built with is asked.</summary>
    [Fact]
    public void The_table_says_what_the_engine_does()
    {
        using var run = HeadlessGame.Create<Empty>(1);
        var world = run.Service<World>();
        var modelled = world.Spawn(new Model(default));
        var onRig = world.Spawn(new OnRig(new FlyCamera()));

        Assert.Equal(Transform.Identity, world.Get<Transform>(modelled));
        Assert.Equal([SceneTransform.Component], Added("model"));
        Assert.Equal([SceneTransform.Component], Added("animated"));

        var camera = Assert.Single(AddedComponents.To(new HashSet<string> { "onRig" }));
        Assert.Equal("camera", camera.Name);
        Assert.Equal(world.Get<Camera>(onRig).Position, Numbers("position"));
        Assert.Equal(world.Get<Camera>(onRig).Target, Numbers("target"));

        // A rig brings no transform, and what's there already is left alone.
        Assert.False(world.Has<Transform>(onRig));
        Assert.Empty(Added("model", SceneTransform.Component));
        Assert.Empty(Added("pointLight"));

        Vector3 Numbers(string name) => camera.Values.GetProperty(name) is var list ? new(list[0].GetSingle(), list[1].GetSingle(), list[2].GetSingle()) : default;
        static string[] Added(params string[] has) => [.. AddedComponents.To(has.ToHashSet()).Select(one => one.Name)];
    }

    /// <summary>A game with nothing in it.</summary>
    private sealed class Empty : IGame
    {
        public void Update(GameTime time)
        {
        }
    }
}
