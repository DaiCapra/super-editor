using System.Numerics;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Scenes;

public class SceneTransformTests
{
    private static Transform? Of(string components) => SceneTransform.Of(
        SceneReader.Read($$"""{ "entities": { "thing": {{components}} } }""").Scene!.Find("thing")!);

    [Fact]
    public void Gives_none_for_an_entity_without_a_transform()
    {
        Assert.Null(Of("""{ "model": "models/door.glb" }"""));
    }

    [Fact]
    public void Reads_what_is_written_and_leaves_the_rest_as_it_starts()
    {
        Assert.Equal(new Transform(new Vector3(1f, 2.5f, -3f), Quaternion.Identity, Vector3.One), Of("""{ "transform": { "position": [1, 2.5, -3] } }"""));
    }

    [Fact]
    public void Turns_by_degrees_round_each_axis()
    {
        var turned = Of("""{ "transform": { "rotation": [0, 90, 0] } }""")!.Value;
        var tipped = Of("""{ "transform": { "rotation": [90, 0, 0] } }""")!.Value;

        // A quarter turn round y, seen from above, takes what pointed along x to point along -z.
        Vectors.AssertNear(-Vector3.UnitZ, Vector3.Transform(Vector3.UnitX, turned.Rotation), within: 5e-5f);
        Vectors.AssertNear(Vector3.UnitZ, Vector3.Transform(Vector3.UnitY, tipped.Rotation), within: 5e-5f);
    }

    [Theory]
    [InlineData("2", 2f, 2f, 2f)]
    [InlineData("[1, 3, 0.5]", 1f, 3f, 0.5f)]
    public void Takes_a_scale_as_one_number_or_as_three(string scale, float x, float y, float z)
    {
        Assert.Equal(new Vector3(x, y, z), Of($$"""{ "transform": { "scale": {{scale}} } }""")!.Value.Scale);
    }

    [Theory]
    [InlineData("""{ "transform": {} }""")]
    [InlineData("""{ "transform": "here" }""")]
    [InlineData("""{ "transform": { "position": [1, 2], "rotation": "north", "scale": [1, "two", 3] } }""")]
    public void Reads_a_value_it_cannot_as_if_it_were_left_out(string components)
    {
        Assert.Equal(Transform.Identity, Of(components));
    }
}
