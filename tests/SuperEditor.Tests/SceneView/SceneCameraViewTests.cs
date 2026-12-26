using System.Numerics;
using Super;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>The scene view's camera looking straight along an axis, with no perspective.</summary>
public class SceneCameraViewTests
{
    private static readonly Vector2 Screen = new(900f, 600f);

    private static readonly Vector3 Pivot = new(1f, 2f, 3f);

    public static TheoryData<CameraView> Sides => [.. CameraViews.All.Where(view => view != CameraView.Perspective)];

    private static SceneCamera Camera(CameraView view = CameraView.Perspective)
    {
        var camera = new SceneCamera { Pivot = Pivot, Yaw = 0.4f, Pitch = 0.3f, Distance = 10f };
        camera.LookFrom(view);
        return camera;
    }

    private static Vector2 Pixel(SceneCamera camera, Vector3 point) => camera.Current.Pixel(point, Screen)!.Value;

    private static void AssertPixel(Vector2 expected, Vector2 actual) =>
        Assert.True(Vector2.Distance(expected, actual) < 0.5f, $"Expected {expected}, and got {actual}.");

    [Theory]
    [InlineData(CameraView.Top, "x", "-z")]
    [InlineData(CameraView.Bottom, "x", "z")]
    [InlineData(CameraView.Front, "x", "y")]
    [InlineData(CameraView.Back, "-x", "y")]
    [InlineData(CameraView.Right, "-z", "y")]
    [InlineData(CameraView.Left, "z", "y")]
    public void Looks_straight_along_an_axis_with_the_same_way_right_and_up_each_time(CameraView view, string right, string up)
    {
        var camera = Camera(view);

        Assert.True(camera.Current.IsOrthographic);
        var middle = Screen / 2f;
        AssertPixel(middle, Pixel(camera, Pivot));
        var across = Pixel(camera, Pivot + Way(right)) - middle;
        var above = Pixel(camera, Pivot + Way(up)) - middle;
        Assert.True(across.X > 10f && MathF.Abs(across.Y) < 0.1f, $"{right} should go to the right, and goes {across}.");
        Assert.True(above.Y < -10f && MathF.Abs(above.X) < 0.1f, $"{up} should go up, and goes {above}.");

        // However far away something is, it's in the same place.
        var forward = Vector3.Cross(Way(up), Way(right));
        AssertPixel(Pixel(camera, Pivot + Way(right)), Pixel(camera, Pivot + Way(right) + forward * 300f));
        AssertPixel(Pixel(camera, Pivot + Way(right)), Pixel(camera, Pivot + Way(right) - forward * 300f));

        static Vector3 Way(string axis) => (axis[0] == '-' ? -1f : 1f) * (axis[^1] switch { 'x' => Vector3.UnitX, 'y' => Vector3.UnitY, _ => Vector3.UnitZ });
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void Shows_as_much_as_it_did_with_perspective(CameraView view)
    {
        // A line of one unit across the view at the pivot, which is as many pixels long either way.
        var before = Camera();
        var level = Vector3.Normalize(Vector3.Cross(before.Pivot - before.Position, Vector3.UnitY));
        float with = Vector2.Distance(Pixel(before, Pivot), Pixel(before, Pivot + level * 0.01f));

        var camera = Camera(view);
        var across = view is CameraView.Right or CameraView.Left ? Vector3.UnitZ : Vector3.UnitX;
        float without = Vector2.Distance(Pixel(camera, Pivot), Pixel(camera, Pivot + across * 0.01f));

        Assert.Equal(with, without, 1);
    }

    [Fact]
    public void Goes_back_to_the_angle_it_had_with_perspective_from_any_side()
    {
        var camera = Camera(CameraView.Top);
        camera.LookFrom(CameraView.Front);

        camera.LookFrom(CameraView.Perspective);

        Assert.False(camera.Current.IsOrthographic);
        Assert.Equal((0.4f, 0.3f, 10f, Pivot), (camera.Yaw, camera.Pitch, camera.Distance, camera.Pivot));
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void Slides_with_what_is_under_the_cursor(CameraView view)
    {
        var camera = Camera(view);
        var from = new Vector2(200f, 150f);
        var drag = new Vector2(170f, -60f);
        var sight = camera.Current.Ray(from, Screen);
        var grabbed = sight.Origin + sight.Direction * 700f;

        camera.Pan(drag, Screen.Y);

        AssertPixel(from + drag, Pixel(camera, grabbed));
        Assert.Equal(view, camera.View);
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void Zooms_towards_the_cursor_and_keeps_what_is_there_in_its_place(CameraView view)
    {
        var camera = Camera(view);
        var pixel = new Vector2(700f, 90f);
        var sight = camera.Current.Ray(pixel, Screen);
        float before = camera.Current.Size;

        camera.ZoomTowards(sight, 4f);

        Assert.True(camera.Current.Size < before * 0.6f);
        AssertPixel(pixel, Pixel(camera, sight.Origin + sight.Direction * 900f));
        AssertPixel(pixel, Pixel(camera, sight.Origin + sight.Direction * 1100f));

        camera.ZoomTowards(camera.Current.Ray(pixel, Screen), -4f);
        AssertNear(Pivot, camera.Pivot, 0.01f);
    }

    [Theory]
    [InlineData(0.6f)]
    [InlineData(40f)]
    [InlineData(1500f)]
    public void Frames_a_ball_so_all_of_it_is_in_view(float radius)
    {
        var camera = Camera(CameraView.Top);

        camera.Frame(Pivot, radius);

        float top = Pixel(camera, Pivot - Vector3.UnitZ * radius).Y;
        Assert.InRange(top, 0f, Screen.Y / 4f);

        // And what's over and under the middle isn't cut off.
        Assert.NotNull(camera.Current.Pixel(Pivot + Vector3.UnitY * radius, Screen));
        Assert.NotNull(camera.Current.Pixel(Pivot - Vector3.UnitY * radius, Screen));
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void Turning_goes_on_from_there_with_perspective(CameraView view)
    {
        var orbits = Camera(view);
        var looks = Camera(view);
        orbits.Orbit(new Vector2(4f, 0f));
        looks.Look(new Vector2(4f, 0f));

        foreach (var camera in new[] { orbits, looks })
        {
            Assert.Equal(CameraView.Perspective, camera.View);
            Assert.False(camera.Current.IsOrthographic);
            Assert.Equal(10f, Vector3.Distance(camera.Position, camera.Pivot), 3);

            // It hasn't jumped: the pivot is still about in the middle, as four pixels turn it by about a degree.
            Assert.InRange(Vector2.Distance(Pixel(camera, Pivot), Screen / 2f), 0f, 30f);
        }

        Assert.Equal(Pivot, orbits.Pivot);
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void A_button_that_only_went_down_leaves_it_where_it_is(CameraView view)
    {
        var camera = Camera(view);
        var before = camera.Current;

        camera.Look(Vector2.Zero);
        camera.Orbit(Vector2.Zero);

        Assert.Equal(before, camera.Current);
        Assert.Equal(view, camera.View);
    }

    [Fact]
    public void Flying_forwards_shows_less_and_sideways_slides()
    {
        var camera = Camera(CameraView.Top);

        camera.Fly(new Vector3(0f, 0f, 2f));
        Assert.Equal((8f, Pivot), (camera.Distance, camera.Pivot));

        camera.Fly(new Vector3(1f, 2f, 0f));
        AssertNear(Pivot + new Vector3(1f, 0f, -2f), camera.Pivot);
        Assert.Equal(CameraView.Top, camera.View);
    }

    [Fact]
    public void Centers_a_point_and_shows_as_much_of_it()
    {
        var camera = Camera(CameraView.Front);

        camera.Center(new Vector3(-4f, 1f, -20f));

        Assert.Equal(10f, camera.Distance);
        AssertPixel(Screen / 2f, Pixel(camera, new Vector3(-4f, 1f, 5f)));
    }

    [Theory]
    [InlineData(0f, 6f, 8f)]
    [InlineData(-3f, 1f, 0f)]
    [InlineData(2f, -5f, -4f)]
    public void Stands_where_it_is_put_and_looks_at_the_target(float x, float y, float z)
    {
        var camera = Camera(CameraView.Top);
        var target = new Vector3(0f, 1f, 0f);

        camera.Place(new Vector3(x, y, z), target);

        AssertNear(new Vector3(x, y, z), camera.Position);
        Assert.Equal((target, false), (camera.Current.Target, camera.Current.IsOrthographic));
    }

    [Fact]
    public void Put_straight_above_a_point_it_looks_down_as_far_as_it_can()
    {
        var camera = Camera();

        camera.Place(new Vector3(0f, 9f, 0f), Vector3.Zero);

        AssertNear(new Vector3(0f, 9f, 0f), camera.Position, 0.2f);
        Assert.Equal(0.4f, camera.Yaw);
    }

    [Fact]
    public void Looks_through_another_camera_exactly_until_it_moves()
    {
        var camera = Camera(CameraView.Top);
        var other = new Camera(new Vector3(0f, 6f, 8f), Vector3.Zero, 0.3f) { Shift = new Vector2(0.2f, 0f) };

        camera.LookThrough(other);

        Assert.Equal(other, camera.Current);
        camera.FieldOfView = 1f;
        Assert.Equal(other, camera.Current);

        camera.Zoom(1f);
        Assert.Equal((1f, Vector2.Zero), (camera.Current.FieldOfView, camera.Current.Shift));
        AssertNear(Vector3.Zero, camera.Pivot);
        Assert.Equal(8.5f, camera.Distance, 3);
    }

    [Fact]
    public void Every_view_is_known_by_its_name()
    {
        Assert.Equal(Enum.GetValues<CameraView>().Order(), CameraViews.All.Order());
        Assert.All(CameraViews.All, view => Assert.Equal(view, CameraViews.Named(CameraViews.NameOf(view))));
        Assert.Equal(["perspective", "top", "front", "right", "left", "back", "bottom"], CameraViews.Names);
        Assert.Equal(CameraView.Right, CameraViews.Named("side"));
        Assert.Null(CameraViews.Named("Top"));
        Assert.Null(CameraViews.Named(null));
    }
}
