using System.Numerics;
using Rendition;
using Super;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using static SuperEditor.Tests.SceneView.CookedBuild;
using static SuperEditor.Tests.SceneView.SceneViewHost;

namespace SuperEditor.Tests.SceneView;

/// <summary>What the picture of the scene view has for each entity with a model.</summary>
public class SceneModelPictureTests
{
    private const string Mixed = """
        {
          "entities": {
            "ball": { "model": { "value": "sphere", "color": [1, 0, 0.5], "opacity": 0.5 } },
            "log": { "model": { "value": "log.glb", "meshes": ["Bark"] }, "transform": { "position": [0, 0, 5] } },
            "lost": { "model": "lost.glb" },
          },
        }
        """;

    private static readonly ModelData Log = Block(new Vector3(2f, 0f, 0f), new Vector3(4f, 2f, 1f), mesh: "Bark");

    /// <summary>What shows for each entity with a model, and where it's counted from the entity, in the file's order.</summary>
    private static List<(Model Model, Transform Place)> Shown(SceneViewHost<EditorGame> host)
    {
        var shown = new List<(Model, Transform)>();
        var world = host.Viewport.Game!.World;
        foreach (var body in world.Query<Model, Parent>())
        {
            shown.Add((body.First, world.Get<Transform>(body.Entity)));
        }

        return shown;
    }

    [Fact]
    public void Has_shapes_and_built_models_as_they_are_and_a_box_for_the_rest()
    {
        using var host = StartBuilt(Mixed, ("log.glb", Log));

        var shown = Shown(host);

        // With no window to wait for, they're there from the first frame.
        Assert.Equal(1, host.Viewport.Game!.Builds);
        Assert.Equal(3, shown.Count);
        Assert.Equal(new Model(ModelRef.Sphere, new Vector3(1f, 0f, 0.5f), Opacity: 0.5f), shown[0].Model);
        Assert.Equal(Transform.Identity, shown[0].Place);

        Assert.False(shown[1].Model.Value.IsBuiltIn);
        Assert.Equal(Transform.Identity, shown[1].Place);
        Assert.NotNull(shown[1].Model.Meshes);
        Assert.Null(shown[1].Model.Color);

        Assert.Equal(ModelRef.Cube, shown[2].Model.Value);
        Assert.Equal(PlacedEntity.StandIn, shown[2].Place);
        Assert.NotNull(shown[2].Model.Color);
    }

    [Fact]
    public void Shows_all_of_a_model_that_has_no_mesh_of_the_name()
    {
        using var host = StartBuilt(Mixed.Replace("Bark", "Leaves"), ("log.glb", Log));

        var log = Shown(host)[1].Model;

        Assert.False(log.Value.IsBuiltIn);
        Assert.Null(log.Meshes);
    }

    [Fact]
    public void Selects_a_model_by_a_click_where_it_is_and_not_where_its_entity_stands()
    {
        using var host = StartBuilt("""{ "entities": { "log": { "model": "log.glb" } } }""", ("log.glb", Log));

        host.ClickAt(new Vector3(3f, 1f, 0.5f));
        Assert.Equal("log", host.Session.Selected);

        host.ClickAt(new Vector3(0f, 0.5f, 0f));
        Assert.Null(host.Session.Selected);
    }

    [Fact]
    public void Draws_again_and_shows_the_other_model_once_the_game_was_built_with_one()
    {
        using var host = StartBuilt(Mixed, ("log.glb", Log));
        host.Run.Ticks(LongEnough);
        host.AssertRests();
        var (was, builds) = (Shown(host)[1].Model.Value, host.Viewport.Game!.Builds);

        Write(host.Project, ("log.glb", Block(Vector3.Zero, Vector3.One)), ("lost.glb", Log));
        host.Run.Ticks(SceneModels.LookEvery);
        Assert.Equal(builds + 1, host.Viewport.Game.Builds);
        Assert.NotEqual(was, Shown(host)[1].Model.Value);
        Assert.False(Shown(host)[2].Model.Value.IsBuiltIn);
        host.Run.Ticks(LongEnough);
        host.AssertRests();

        Write(host.Project);
        host.Run.Ticks(SceneModels.LookEvery + 1);
        Assert.All(Shown(host).Skip(1), body => Assert.Equal(ModelRef.Cube, body.Model.Value));
    }

    [Fact]
    public void Keeps_the_models_in_a_picture_of_another_size()
    {
        using var host = StartBuilt(Mixed, ("log.glb", Log));

        var model = Shown(host)[1].Model.Value;
        int builds = host.Viewport.Game!.Builds;

        host.ScaleToNewSize();

        Assert.Equal(2, host.Viewport.Pictures);
        Assert.Equal(builds, host.Viewport.Game.Builds);
        Assert.False(model.IsBuiltIn);
        Assert.Equal(model, Shown(host)[1].Model.Value);
    }

    [Fact]
    public void Draws_a_box_round_each_thing_only_over_the_shaded_wireframe()
    {
        using var host = StartBare(yard: """{ "entities": { "ball": { "model": "sphere" }, "crate": { "model": "models/crate.glb" } } }""");
        int Edges() => host.Run.Debug.Lines.ToArray().Count(line => line.Look == new DebugLook(Thickness: 1.5f));

        foreach (var mode in Enum.GetValues<DrawMode>())
        {
            host.Viewport.Drawing.Mode = mode;
            host.Run.Ticks(2);
            Assert.Equal(mode == DrawMode.ShadedWireframe ? 24 : 0, Edges());
        }
    }
}
