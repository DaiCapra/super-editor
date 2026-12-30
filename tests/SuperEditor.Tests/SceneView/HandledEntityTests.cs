using System.Numerics;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>What a change in the world makes of an entity's own numbers.</summary>
public class HandledEntityTests
{
    private static HandledEntity Entity(TransformValues values, Matrix4x4? parent = null) => new("thing", values, parent ?? Matrix4x4.Identity);

    private static TransformValues At(float x, float y, float z) => TransformValues.Unchanged with { Position = new Vector3(x, y, z) };

    [Fact]
    public void Moves_the_same_way_in_the_world_under_a_parent_that_is_turned_and_bigger()
    {
        var parent = Matrix4x4.CreateScale(2f) * Matrix4x4.CreateRotationY(MathF.PI / 2f) * Matrix4x4.CreateTranslation(5f, 0f, 0f);

        // The z of a parent that's turned a quarter to the left runs along the world's x, and one of it is two units.
        Assert.Equal(new Vector3(0.12345f, 1f, 0.5f), Entity(At(0.12345f, 1f, 0f), parent).Moved(Vector3.UnitX).Position);
        Assert.Equal(new Vector3(1.123f, 1f, 0f), Entity(At(0.12345f, 1f, 0f)).Moved(Vector3.UnitX).Position);
    }

    [Fact]
    public void Writes_more_digits_under_a_parent_that_is_much_bigger()
    {
        var entity = Entity(At(0f, 0f, 0f), Matrix4x4.CreateScale(100f));

        Assert.Equal(0.01234f, entity.Moved(new Vector3(1.234f, 0f, 0f)).Position.X);
    }

    [Fact]
    public void Turns_round_a_point_of_the_world_and_round_itself_as_far()
    {
        var turned = Entity(At(3f, 1f, 0f) with { Rotation = new Vector3(0f, 10f, 0f) }).Turned(new Vector3(1f, 0f, 0f), Vector3.UnitY, 90f);

        Assert.Equal(new Vector3(1f, 1f, -2f), turned.Position);
        Assert.Equal(new Vector3(0f, 100f, 0f), turned.Rotation);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Turns_the_same_way_in_the_world_under_any_parent(float mirrored)
    {
        var parent = Matrix4x4.CreateScale(2f * mirrored, 2f, 2f) * Matrix4x4.CreateFromYawPitchRoll(0.5f, 0.8f, -0.3f) * Matrix4x4.CreateTranslation(1f, 2f, 3f);
        var entity = Entity(At(1f, -1f, 2f) with { Rotation = new Vector3(30f, 200f, -50f) }, parent);
        var axis = Vector3.Normalize(new Vector3(1f, 2f, -1f));
        var point = new Vector3(4f, 0f, -2f);

        var turned = entity.Turned(point, axis, 40f);

        var round = Matrix4x4.CreateTranslation(-point) * Matrix4x4.CreateFromAxisAngle(axis, float.DegreesToRadians(40f)) * Matrix4x4.CreateTranslation(point);
        var expected = SceneTransform.Of(entity.Values).Matrix * parent * round;
        var actual = SceneTransform.Of(turned).Matrix * parent;
        foreach (var corner in new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            AssertNear(Vector3.Transform(corner, expected), Vector3.Transform(corner, actual), within: 5e-3f);
        }
    }

    [Theory]
    [InlineData(0, 2f, 2f, 2f, 0.5f)]
    [InlineData(1, 2f, 1f, 4f, 0.5f)]
    [InlineData(ScaleHandle.All, 2f, 2f, 4f, 1f)]
    [InlineData(ScaleHandle.All, 0f, 0.01f, 0.01f, 0.01f)]
    [InlineData(0, -5f, 0.01f, 2f, 0.5f)]
    public void Scales_one_axis_or_all_and_never_to_nothing_or_past_it(int part, float times, float x, float y, float z)
    {
        var entity = Entity(TransformValues.Unchanged with { Scale = new Vector3(1f, 2f, 0.5f) });

        Assert.Equal(new Vector3(x, y, z), entity.Scaled(part, times).Scale);
    }

    [Fact]
    public void Keeps_a_scale_that_is_a_mirror_one_and_does_not_shrink_what_is_nothing_or_tiny()
    {
        var entity = Entity(TransformValues.Unchanged with { Scale = new Vector3(-1f, 0f, 0.004f) });

        Assert.Equal(new Vector3(-0.01f, 0f, 0.004f), entity.Scaled(ScaleHandle.All, -3f).Scale);
        Assert.Equal(new Vector3(-2f, 0f, 0.008f), entity.Scaled(ScaleHandle.All, 2f).Scale);
    }

    [Fact]
    public void Leaves_out_what_has_no_transform_and_keeps_what_is_inside_a_placed_scene()
    {
        using var project = TempProject.Yard("""
            {
              "entities": {
                "crate": { "transform": { "position": [1, 0, 0] } },
                "note": { "text": "Fragile" },
                "torch": { "scene": "props/torch", "transform": {} },
                "flat": { "transform": { "scale": 0 }, "children": { "on": { "transform": {} } } },
              },
            }
            """);
        var session = project.Open();

        var found = HandledEntity.Of(session.Whole, session.Placed, ["crate", "note", "torch", "torch//flame", "flat/on", "nobody"]);

        Assert.Equal(["crate", "torch", "torch//flame"], found.Select(entity => entity.Path));
    }
}
