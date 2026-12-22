using System.Numerics;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Scenes;

public class SceneTransformTests
{
    private static SceneEntity Entity(string components) =>
        SceneReader.Read($$"""{ "entities": { "thing": {{components}} } }""").Scene!.Find("thing")!;

    [Fact]
    public void Gives_none_for_an_entity_without_a_transform()
    {
        Assert.Null(SceneTransform.Of(Entity("""{ "model": "models/door.glb" }""")));
    }

    [Fact]
    public void Reads_what_is_written_and_leaves_the_rest_as_it_starts()
    {
        var moved = SceneTransform.Of(Entity("""{ "transform": { "position": [1, 2.5, -3] } }"""))!.Value;

        Assert.Equal(new Vector3(1f, 2.5f, -3f), moved.Position);
        Assert.Equal(Quaternion.Identity, moved.Rotation);
        Assert.Equal(Vector3.One, moved.Scale);
        Assert.Equal(Transform.Identity, SceneTransform.Of(Entity("""{ "transform": {} }""")));
    }

    [Fact]
    public void Turns_by_degrees_round_each_axis()
    {
        var turned = SceneTransform.Of(Entity("""{ "transform": { "rotation": [0, 90, 0] } }"""))!.Value;

        // A quarter turn round y, seen from above, takes what pointed along x to point along -z.
        var along = Vector3.Transform(Vector3.UnitX, turned.Rotation);
        Assert.Equal(0f, along.X, 4);
        Assert.Equal(-1f, along.Z, 4);

        var tipped = SceneTransform.Of(Entity("""{ "transform": { "rotation": [90, 0, 0] } }"""))!.Value;
        var up = Vector3.Transform(Vector3.UnitY, tipped.Rotation);
        Assert.Equal(0f, up.Y, 4);
        Assert.Equal(1f, up.Z, 4);
    }

    [Fact]
    public void Takes_a_scale_as_one_number_or_as_three()
    {
        Assert.Equal(new Vector3(2f), SceneTransform.Of(Entity("""{ "transform": { "scale": 2 } }"""))!.Value.Scale);
        Assert.Equal(new Vector3(1f, 3f, 0.5f), SceneTransform.Of(Entity("""{ "transform": { "scale": [1, 3, 0.5] } }"""))!.Value.Scale);
    }

    [Theory]
    [InlineData("""{ "transform": "here" }""")]
    [InlineData("""{ "transform": { "position": [1, 2], "rotation": "north", "scale": [1, "two", 3] } }""")]
    public void Reads_a_value_it_cannot_as_if_it_were_left_out(string components)
    {
        Assert.Equal(Transform.Identity, SceneTransform.Of(Entity(components)));
    }
}
