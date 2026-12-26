using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Scenes;

public class ModelBoxTests
{
    private static SceneEntity Entity(string model) =>
        Assert.Single(SceneReader.Read($$"""{ "entities": { "thing": { "model": {{model}} } } }""").Scene!.Entities);

    private static PlacedEntity Place(string entity) => Assert.Single(ScenePlacement.Of(new WholeScene(
        "yard", SceneReader.Read($$"""{ "entities": { "thing": {{entity}} } }""").Scene!, _ => null)));

    private sealed class Nothing : IGame
    {
        public void Update(GameTime time)
        {
        }
    }

    [Fact]
    public void Knows_every_shape_that_the_game_does_and_how_big_each_is()
    {
        GeneratedMesh[] meshes =
        [
            Shapes.Box(Vector3.One), Shapes.Sphere(), Shapes.Capsule(), Shapes.Cylinder(), Shapes.Cone(), Shapes.Plane(Vector2.One),
            Shapes.Quad(Vector2.One), Shapes.Torus(),
        ];
        using var run = HeadlessGame.Create<Nothing>(1);
        var content = run.Service<Content>();

        Assert.Equal(meshes.Length, BuiltInShape.All.Count);
        foreach (var (shape, mesh) in BuiltInShape.All.Zip(meshes))
        {
            Assert.Equal(shape.Model, content.Model(shape.Name));
            Vectors.AssertNear(mesh.Vertices.Select(vertex => vertex.Position).Aggregate(Vector3.Min), shape.Box.Min, within: 1e-3f);
            Vectors.AssertNear(mesh.Vertices.Select(vertex => vertex.Position).Aggregate(Vector3.Max), shape.Box.Max, within: 1e-3f);
        }

        // The game's answer to a name that's none lists those that are, so one that's added there is missed here.
        string answer = Assert.Throws<ContentException>(() => content.Model("nothing")).Message;
        Assert.EndsWith($"The built-in shapes are {string.Join(", ", BuiltInShape.All.SkipLast(1).Select(shape => shape.Name))} and {BuiltInShape.All[^1].Name}.", answer);
    }

    [Fact]
    public void Puts_the_box_round_a_shape_where_the_shape_is_and_one_that_stands_in_on_the_ground()
    {
        // A capsule reaches one unit above and below its middle, and is stretched and moved with its entity.
        var capsule = Place("""{ "transform": { "position": [5, 0, 0], "scale": [1, 3, 1] }, "model": { "value": "capsule" } }""").Box!.Value;
        Vectors.AssertNear(new Vector3(5f, 3f, 0f), Vector3.Transform(new Vector3(0f, 0.5f, 0f), capsule), within: 1e-4f);
        Vectors.AssertNear(new Vector3(5f, -3f, 0f), Vector3.Transform(new Vector3(0f, -0.5f, 0f), capsule), within: 1e-4f);

        foreach (string name in new[] { "models/capsule.glb", "Capsule" })
        {
            Vectors.AssertNear(new Vector3(0f, 0.5f, 0f), Place($$"""{ "model": "{{name}}" }""").Box!.Value.Translation, within: 1e-4f);
        }
    }

    [Fact]
    public void Lets_a_click_hit_a_shape_that_is_flat()
    {
        var plane = Place("""{ "transform": { "scale": 10 }, "model": "plane" }""");

        Assert.Equal("thing", ScenePlacement.Pick([plane], new Ray(new Vector3(4f, 5f, -4f), -Vector3.UnitY)));
        Assert.Null(ScenePlacement.Pick([plane], new Ray(new Vector3(6f, 5f, -4f), -Vector3.UnitY)));
    }

    [Fact]
    public void Gives_each_entity_the_box_of_its_model_and_leaves_the_rest()
    {
        var known = Place("""{ "transform": { "position": [1, 0, 0] }, "model": "models/log.glb" }""");
        var other = Place("""{ "model": "models/other.glb" }""");

        var sized = ScenePlacement.Sized([known, other], new Dictionary<string, ModelBox> { ["models/log.glb"] = new(new Vector3(2f, 0f, 0f), new Vector3(4f, 6f, 1f)) });

        Vectors.AssertNear(new Vector3(4f, 3f, 0.5f), sized[0].Box!.Value.Translation, within: 1e-4f);
        Assert.Same(other, sized[1]);
    }

    [Fact]
    public void Reads_what_a_model_component_changes_about_the_model()
    {
        var dress = ModelDress.Of(Entity("""{ "value": "cube", "color": [1, 0.5, 0], "opacity": 0.25, "meshes": ["Head", "Hat"] }"""));

        Assert.Equal(new Vector3(1f, 0.5f, 0f), dress.Color);
        Assert.Equal(0.25f, dress.Opacity);
        Assert.Equal(["Head", "Hat"], dress.Meshes);
    }

    [Theory]
    [InlineData("\"cube\"", null)]
    [InlineData("""{ "value": "cube", "color": null, "opacity": null, "meshes": null }""", null)]
    [InlineData("""{ "value": "cube", "color": [1, 2], "opacity": "half", "meshes": "Head" }""", null)]
    [InlineData("""{ "value": "cube", "opacity": 7, "meshes": [3] }""", 1f)]
    [InlineData("""{ "value": "cube", "opacity": -1 }""", 0f)]
    public void Leaves_a_model_as_it_is_for_what_the_game_would_not_read(string model, float? opacity)
    {
        var dress = ModelDress.Of(Entity(model));

        Assert.Null(dress.Color);
        Assert.Equal(opacity, dress.Opacity);
        Assert.Empty(dress.Meshes);
    }
}
