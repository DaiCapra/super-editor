using System.Numerics;
using Super;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.SceneView;

/// <summary>The scale handle's geometry by itself: its boxes, which one a point is on, and what a drag makes of a size.</summary>
public class ScaleHandleTests
{
    private static readonly Vector2 Screen = new(800f, 600f);

    private static readonly Camera Slanted = new(new Vector3(4f, 4f, 10f), Vector3.Zero, 50f * MathF.PI / 180f);

    private static readonly Camera Flat = Camera.Orthographic(new Vector3(4f, 4f, 10f), Vector3.Zero, 10f);

    /// <summary>On an entity that's turned a quarter to the left, so its own x points away from the camera.</summary>
    private static readonly HandlePlace Turned = new(Vector3.Zero, Matrix4x4.Identity, new Vector3(0f, 90f, 0f));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Has_a_box_along_each_of_the_entitys_own_axes_and_one_in_the_middle(bool flat)
    {
        var camera = flat ? Flat : Slanted;
        for (int axis = 0; axis < 3; axis++)
        {
            var line = ScaleHandle.Line(camera, Screen.Y, Turned, axis)!.Value;
            var from = camera.Pixel(line.From, Screen)!.Value;
            var to = camera.Pixel(line.To, Screen)!.Value;
            var along = Vector2.Normalize(to - from);
            Assert.Equal(axis, ScaleHandle.At(camera, Screen, Turned, to));
            Assert.Equal(axis, ScaleHandle.At(camera, Screen, Turned, Vector2.Lerp(from, to, 0.6f)));
            Assert.Null(ScaleHandle.At(camera, Screen, Turned, to + along * (MoveHandle.Reach + 1f)));
            Assert.Equal(ScaleHandle.All, ScaleHandle.At(camera, Screen, Turned, from + along * 5f));
        }

        var x = ScaleHandle.Line(camera, Screen.Y, Turned, 0)!.Value;
        Vectors.AssertNear(-Vector3.UnitZ, Vector3.Normalize(x.To - x.From));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Doubles_with_a_drag_as_long_as_the_handle_and_gets_to_nothing_at_the_middle(bool flat)
    {
        var camera = flat ? Flat : Slanted;
        var (from, to) = ScaleHandle.Line(camera, Screen.Y, Turned, 1)!.Value;
        Ray Sight(Vector3 point) => camera.Ray(camera.Pixel(point, Screen)!.Value, Screen);
        float Times(Vector3 end) => ScaleHandle.Times(camera, Screen.Y, Turned, 1, Sight(to), Sight(end))!.Value;

        Assert.Equal(2f, Times(to + (to - from)), 2);
        Assert.Equal(1f, Times(to), 2);
        Assert.Equal(0f, Times(from), 2);
        Assert.True(Times(from - (to - from)) < 0f);
    }

    [Fact]
    public void Grows_from_the_middle_with_a_drag_to_the_right_or_up()
    {
        var from = new Vector2(100f, 100f);

        Assert.Equal(2f, ScaleHandle.Times(from, from + new Vector2(MoveHandle.ArrowLength, 0f)));
        Assert.Equal(2f, ScaleHandle.Times(from, from - new Vector2(0f, MoveHandle.ArrowLength)));
        Assert.Equal(0.5f, ScaleHandle.Times(from, from - new Vector2(MoveHandle.ArrowLength / 2f, 0f)));
        Assert.Equal(1f, ScaleHandle.Times(from, from));
    }

    [Fact]
    public void Has_nothing_to_hold_behind_the_camera()
    {
        Assert.Null(ScaleHandle.At(Slanted, Screen, Turned with { Origin = Slanted.Position * 2f }, Screen / 2f));
    }
}
