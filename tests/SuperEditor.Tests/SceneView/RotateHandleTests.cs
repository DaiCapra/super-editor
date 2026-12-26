using System.Numerics;
using Super;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>The rotate handle's geometry by itself: its rings, which one a point is on, and how far a drag turns.</summary>
public class RotateHandleTests
{
    private static readonly Vector2 Screen = new(800f, 600f);

    /// <summary>In front of the origin and a little above and beside it, so all three rings show.</summary>
    private static readonly Camera Slanted = new(new Vector3(6f, 5f, 9f), Vector3.Zero, 50f * MathF.PI / 180f);

    private static readonly Camera Flat = Camera.Orthographic(new Vector3(6f, 5f, 9f), Vector3.Zero, 10f);

    private static readonly HandlePlace AtOrigin = new(Vector3.Zero, Matrix4x4.Identity);

    /// <summary>A place under a parent that's moved, turned and made bigger, on an entity that's turned every way.</summary>
    private static readonly HandlePlace Turned = new(
        new Vector3(1f, 0f, 0f),
        Matrix4x4.CreateScale(2f) * Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateRotationX(0.3f),
        new Vector3(20f, -40f, 65f));

    public static TheoryData<int, bool> Axes => new() { { 0, false }, { 1, false }, { 2, false }, { 0, true }, { 1, true }, { 2, true } };

    private static Camera CameraOf(bool flat) => flat ? Flat : Slanted;

    /// <summary>Where on the screen a ring is at an angle in degrees.</summary>
    private static Vector2 Pixel(in Camera camera, in HandlePlace place, int axis, float degrees)
    {
        float size = RotateHandle.Radius * HandleSize.UnitAt(camera, Screen.Y, place.Origin)!.Value;
        return camera.Pixel(place.Origin + RotateHandle.Ring(place, axis).At(float.DegreesToRadians(degrees)) * size, Screen)!.Value;
    }

    /// <summary>Turning the ring's own number by some degrees takes what's on the ring that much further round it.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Has_a_ring_for_each_number_of_the_file_that_goes_the_way_the_number_turns(int axis)
    {
        var parents = new[] { Turned.Parent, Matrix4x4.CreateScale(-1f, 1f, 1f), Matrix4x4.CreateScale(1f, 3f, 0.5f) };
        Assert.All(parents, parent =>
        {
            var place = Turned with { Parent = parent };
            var ring = RotateHandle.Ring(place, axis);
            var further = place.Rotation.WithElement(axis, place.Rotation[axis] + 30f);

            // A point of the entity that's on the ring now, as the entity has it.
            Matrix4x4 World(Vector3 degrees) => SceneTransform.Of(new TransformValues(Vector3.Zero, degrees, Vector3.One)).Matrix * parent;
            Assert.True(Matrix4x4.Invert(World(place.Rotation), out var toEntity));
            var own = Vector3.TransformNormal(ring.At(0.4f), toEntity);

            AssertNear(ring.At(0.4f + float.DegreesToRadians(30f)), Vector3.TransformNormal(own, World(further)));
        });
    }

    [Theory]
    [MemberData(nameof(Axes))]
    public void Turns_as_far_as_the_mouse_goes_round_the_ring(int axis, bool flat)
    {
        var camera = CameraOf(flat);
        foreach (var place in new[] { AtOrigin, Turned })
        {
            foreach (float by in new[] { 25f, -100f, 170f })
            {
                var from = camera.Ray(Pixel(camera, place, axis, 10f), Screen);
                var to = camera.Ray(Pixel(camera, place, axis, 10f + by), Screen);
                Assert.Equal(by, RotateHandle.Turned(camera, Screen.Y, place, axis, from, to)!.Value, 1);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Turns_a_ring_that_is_seen_from_its_edge_by_the_way_along_it(bool flat)
    {
        // Level with the entity, so the rings for x and y are lines across it.
        var eye = new Vector3(0f, 0f, 10f);
        var camera = flat ? Camera.Orthographic(eye, Vector3.Zero, 10f) : new Camera(eye, Vector3.Zero, 1f);
        var middle = Screen / 2f;
        float Turn(int axis, Vector2 by) =>
            RotateHandle.Turned(camera, Screen.Y, AtOrigin, axis, camera.Ray(middle, Screen), camera.Ray(middle + by, Screen))!.Value;

        // What's in front goes along with the mouse: down for a turn round x, and to the right for one round y.
        const float quarter = RotateHandle.Radius * MathF.PI / 2f;
        Assert.InRange(Turn(0, new Vector2(0f, quarter)), 85f, 95f);
        Assert.InRange(Turn(1, new Vector2(quarter, 0f)), 85f, 95f);
        Assert.InRange(Turn(1, new Vector2(-quarter, 40f)), -95f, -85f);
        Assert.Equal(1, RotateHandle.At(camera, Screen, AtOrigin, middle + new Vector2(30f, 1f)));
    }

    [Theory]
    [MemberData(nameof(Axes))]
    public void Finds_the_ring_a_point_is_on_where_it_shows_and_none_a_little_further_off(int axis, bool flat)
    {
        var camera = CameraOf(flat);
        var ring = RotateHandle.Ring(AtOrigin, axis);
        float front = float.RadiansToDegrees(MathF.Atan2(Vector3.Dot(ring.Second, camera.Position), Vector3.Dot(ring.First, camera.Position)));
        var on = Pixel(camera, AtOrigin, axis, front);
        var away = Vector2.Normalize(on - Screen / 2f);

        Assert.Equal(axis, RotateHandle.At(camera, Screen, AtOrigin, on));
        Assert.Equal(axis, RotateHandle.At(camera, Screen, AtOrigin, on + away * (MoveHandle.Reach - 1f)));
        Assert.NotEqual(axis, RotateHandle.At(camera, Screen, AtOrigin, on + away * (MoveHandle.Reach + 1f)));

        // Behind the entity it doesn't show, so it can't be held there either.
        Assert.NotEqual(axis, RotateHandle.At(camera, Screen, AtOrigin, Pixel(camera, AtOrigin, axis, front + 180f)));
    }

    [Fact]
    public void Is_the_same_size_on_the_screen_from_any_distance_and_in_any_view()
    {
        Camera[] cameras =
        [
            new(new Vector3(0f, 0f, 3f), Vector3.Zero, 1f),
            new(new Vector3(0f, 0f, 400f), Vector3.Zero, 1f),
            Camera.Orthographic(new Vector3(0f, 0f, 50f), Vector3.Zero, 4f),
            Camera.Orthographic(new Vector3(0f, 0f, 50f), Vector3.Zero, 90f),
        ];

        Assert.All(cameras, camera => Assert.All(new[] { 0f, 77f, 200f }, angle =>
            Assert.Equal(RotateHandle.Radius, Vector2.Distance(Screen / 2f, Pixel(camera, AtOrigin, 2, angle)), 1)));
    }

    [Fact]
    public void Has_no_rings_for_what_is_behind_the_camera()
    {
        var behind = AtOrigin with { Origin = Slanted.Position * 2f };

        Assert.Null(RotateHandle.At(Slanted, Screen, behind, Screen / 2f));
        Assert.Null(RotateHandle.Turned(Slanted, Screen.Y, behind, 1, Slanted.Ray(Vector2.Zero, Screen), Slanted.Ray(Screen, Screen)));
    }
}
