using System.Numerics;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

public class SceneCameraTests
{
    private static SceneCamera Camera() => new() { Pivot = new Vector3(1f, 2f, 3f), Yaw = 0.4f, Pitch = 0.3f, Distance = 10f };

    private static Vector3 Forward(SceneCamera camera) => Vector3.Normalize(camera.Pivot - camera.Position);

    [Fact]
    public void Looks_at_its_pivot_from_its_distance()
    {
        var camera = new SceneCamera { Pivot = new Vector3(1f, 2f, 3f), Yaw = 0f, Pitch = 0f, Distance = 10f };

        AssertNear(new Vector3(1f, 2f, 13f), camera.Position);
        Assert.Equal(camera.Pivot, camera.Current.Target);
        Assert.Equal(camera.Position, camera.Current.Position);
    }

    [Fact]
    public void Orbits_round_its_pivot_so_the_scene_follows_the_hand()
    {
        var camera = Camera();
        var right = Vector3.Normalize(Vector3.Cross(Forward(camera), Vector3.UnitY));
        var before = camera.Position;

        camera.Orbit(new Vector2(40f, 0f));

        Assert.Equal(new Vector3(1f, 2f, 3f), camera.Pivot);
        Assert.Equal(10f, Vector3.Distance(camera.Position, camera.Pivot), 3);
        Assert.True(Vector3.Dot(camera.Position - before, right) < 0f, "Dragging right should take the camera round to the left.");

        float height = camera.Position.Y;
        camera.Orbit(new Vector2(0f, 40f));
        Assert.True(camera.Position.Y > height, "Dragging down should lift the camera.");
    }

    [Fact]
    public void Never_orbits_past_straight_up_or_down()
    {
        var camera = Camera();

        camera.Orbit(new Vector2(0f, 100000f));
        Assert.InRange(camera.Pitch, 1.5f, MathF.PI / 2f - 0.001f);

        camera.Orbit(new Vector2(0f, -200000f));
        Assert.InRange(camera.Pitch, -MathF.PI / 2f + 0.001f, -1.5f);
    }

    [Fact]
    public void Looks_round_from_where_it_stands()
    {
        var camera = Camera();
        var eye = camera.Position;
        var right = Vector3.Normalize(Vector3.Cross(Forward(camera), Vector3.UnitY));
        var ahead = Forward(camera);

        camera.Look(new Vector2(60f, 0f));

        AssertNear(eye, camera.Position);
        Assert.Equal(10f, camera.Distance);
        Assert.True(Vector3.Dot(Forward(camera), right) > 0.1f, "Moving the mouse right should turn the view right.");

        camera.Look(new Vector2(-60f, 50f));
        AssertNear(eye, camera.Position);
        Assert.True(Forward(camera).Y < ahead.Y, "Moving the mouse down should turn the view down.");
    }

    [Fact]
    public void Pans_so_what_is_at_the_pivot_stays_under_the_cursor()
    {
        var camera = Camera();
        var shot = camera.Current;
        var screen = new Vector2(800f, 600f);
        var grabbed = camera.Pivot;
        var drag = new Vector2(120f, -45f);

        camera.Pan(drag, screen.Y);

        // The point that was in the middle of the view is now where the drag took it.
        var now = camera.Current.Pixel(grabbed, screen)!.Value;
        Assert.Equal(screen.X / 2f + drag.X, now.X, 0);
        Assert.Equal(screen.Y / 2f + drag.Y, now.Y, 0);
        Assert.Equal(0f, Vector3.Dot(camera.Pivot - grabbed, Vector3.Normalize(shot.Target - shot.Position)), 3);
        Assert.Equal(10f, camera.Distance);
    }

    [Fact]
    public void Zooms_by_a_share_of_its_distance_and_stops_at_its_limits()
    {
        var camera = Camera();

        camera.Zoom(1f);
        Assert.Equal(8.5f, camera.Distance, 3);
        camera.Zoom(-1f);
        Assert.Equal(10f, camera.Distance, 3);

        camera.Zoom(1000f);
        Assert.Equal(SceneCamera.MinDistance, camera.Distance);
        camera.Zoom(-1000f);
        Assert.Equal(SceneCamera.MaxDistance, camera.Distance);
        Assert.Equal(new Vector3(1f, 2f, 3f), camera.Pivot);
    }

    [Fact]
    public void Flies_the_way_it_looks_and_takes_its_pivot_along()
    {
        var camera = Camera();
        var eye = camera.Position;
        var ahead = Forward(camera);

        camera.Fly(new Vector3(0f, 0f, 2f));
        AssertNear(eye + ahead * 2f, camera.Position);

        var right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitY));
        var up = Vector3.Cross(right, ahead);
        camera.Fly(new Vector3(0f, 3f, 0f));
        AssertNear(eye + ahead * 2f + up * 3f, camera.Position);

        camera.Fly(new Vector3(1f, 0f, 0f));
        AssertNear(eye + ahead * 2f + up * 3f + right, camera.Position);
    }

    [Fact]
    public void Zooms_towards_a_direction_so_what_is_there_stays_where_it_is_in_the_view()
    {
        var camera = Camera();
        var screen = new Vector2(800f, 600f);
        var pixel = new Vector2(620f, 140f);
        var sight = camera.Current.Ray(pixel, screen);
        var there = sight.Origin + sight.Direction * camera.Distance;

        camera.ZoomTowards(sight, 3f);

        Assert.True(camera.Distance < 10f);
        var now = camera.Current.Pixel(there, screen)!.Value;
        Assert.Equal(pixel.X, now.X, 0);
        Assert.Equal(pixel.Y, now.Y, 0);
    }

    [Fact]
    public void Centers_a_point_without_turning_or_getting_nearer()
    {
        var camera = Camera();
        var ahead = Forward(camera);
        var point = new Vector3(2f, 1f, 0f);
        float depth = Vector3.Dot(point - camera.Position, ahead);

        camera.Center(point);

        Assert.Equal(point, camera.Pivot);
        Assert.Equal(depth, camera.Distance, 3);
        AssertNear(ahead, Forward(camera));
    }

    [Theory]
    [InlineData(0.01f)]
    [InlineData(4f)]
    [InlineData(250f)]
    public void Frames_a_ball_so_all_of_it_is_in_view(float radius)
    {
        var camera = Camera();
        var center = new Vector3(-7f, 1f, 20f);
        var screen = new Vector2(900f, 600f);

        camera.Frame(center, radius);

        Assert.Equal(center, camera.Pivot);
        Assert.Equal(0.4f, camera.Yaw);

        // The ball's top, as the camera sees it, is inside the picture, and so is its bottom.
        var up = camera.Current.Up;
        var top = camera.Current.Pixel(center + up * radius, screen)!.Value;
        var bottom = camera.Current.Pixel(center - up * radius, screen)!.Value;
        Assert.InRange(top.Y, 0f, screen.Y / 2f);
        Assert.InRange(bottom.Y, screen.Y / 2f, screen.Y);
    }

    [Theory]
    [InlineData(10f)]
    [InlineData(100f)]
    public void Frames_a_ball_at_any_angle_so_it_fills_as_much_of_the_view(float degrees)
    {
        var camera = Camera();
        camera.FieldOfView = degrees * MathF.PI / 180f;
        var center = new Vector3(-7f, 1f, 20f);

        camera.Frame(center, 4f);

        // How far off the middle the ball's edge is, as a share of half the view's angle.
        float edge = MathF.Asin(4f / camera.Distance);
        Assert.InRange(edge / (camera.FieldOfView / 2f), 0.7f, 0.9f);
        Assert.Equal(camera.FieldOfView, camera.Current.FieldOfView);
    }
}
