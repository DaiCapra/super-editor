using System.Numerics;
using Super;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>The move handle's geometry by itself: its arrows, which one a point is on, and places along one.</summary>
public class MoveHandleTests
{
    private const string Yard = """
        {
          "entities": {
            "crate": { "transform": { "position": [1, 2, 3] }, "model": "models/crate.glb" },
            "cart": {
              "transform": { "position": [4, 0, 0], "rotation": [0, 90, 0], "scale": 2 },
              "children": {
                "lamp": { "transform": { "position": [1, 0, 0] } },
                "note": { "model": "models/note.glb" },
              },
            },
            "flat": {
              "transform": { "scale": [1, 0, 1] },
              "children": { "on": { "transform": {} } },
            },
            "torch": { "scene": "props/torch", "transform": { "position": [0, 0, 5] } },
            "rules": { "music": {} },
          },
        }
        """;

    private static readonly Vector2 Screen = new(800f, 600f);

    /// <summary>Ten units in front of the origin and a little above and beside it, so all three axes show.</summary>
    private static readonly Camera Camera = new(new Vector3(4f, 4f, 10f), Vector3.Zero, 50f * MathF.PI / 180f);

    private static readonly HandlePlace AtOrigin = new(Vector3.Zero, Matrix4x4.Identity);

    private static Vector2 Pixel(Vector3 point) => Camera.Pixel(point, Screen)!.Value;

    private static TempProject Project() => TempProject.With(
        ("yard", Yard),
        ("props/torch", """{ "entities": { "bracket": {}, "flame": { "transform": { "position": [0, 1, 0] }, "model": "models/flame.glb" } } }"""));

    private static HandlePlace? PlaceOf(SceneSession session, string? path) => MoveHandle.Of(session.Whole, session.Placed, path);

    [Fact]
    public void Stands_on_an_entity_along_its_parents_axes()
    {
        using var project = Project();
        var session = project.Open();

        var crate = PlaceOf(session, "crate")!.Value;
        AssertNear(new Vector3(1f, 2f, 3f), crate.Origin);
        AssertNear(Vector3.UnitX, crate.Unit(0));
        AssertNear(Vector3.UnitY, crate.Unit(1));
        AssertNear(Vector3.UnitZ, crate.Unit(2));

        // The cart is turned a quarter to the left and twice its size, so one x to the lamp on it is two units away from
        // the camera.
        var lamp = PlaceOf(session, "cart/lamp")!.Value;
        AssertNear(new Vector3(4f, 0f, -2f), lamp.Origin);
        AssertNear(-2f * Vector3.UnitZ, lamp.Unit(0));
        AssertNear(2f * Vector3.UnitY, lamp.Unit(1));
        AssertNear(2f * Vector3.UnitX, lamp.Unit(2));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nobody")]
    [InlineData("rules")]
    [InlineData("cart/note")]
    [InlineData("torch//bracket")]
    [InlineData("flat/on")]
    public void Stands_nowhere_for_what_has_no_position_of_its_own_in_the_open_scene(string? path)
    {
        using var project = Project();
        var session = project.Open();

        Assert.Null(PlaceOf(session, path));
        Assert.NotNull(PlaceOf(session, "torch"));
        Assert.NotNull(PlaceOf(session, "flat"));
    }

    [Fact]
    public void Stands_on_an_entity_that_has_its_transform_from_the_scene_it_places()
    {
        using var project = TempProject.YardWithLamp("""
            { "entities": { "cart": { "transform": { "scale": 2 }, "children": { "lamp": { "scene": "props/lamp" }, "torch": { "scene": "props/torch" } } } } }
            """);
        var session = project.Open();

        var lamp = PlaceOf(session, "cart/lamp")!.Value;
        AssertNear(new Vector3(0f, 4f, 0f), lamp.Origin);
        AssertNear(2f * Vector3.UnitX, lamp.Unit(0));
        Assert.NotNull(PlaceOf(session, "cart/lamp//flame"));
        Assert.Null(PlaceOf(session, "cart/torch")); // Its scene has two entities at its top, and it holds them with no place of its own.
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(20f)]
    [InlineData(400f)]
    public void Is_the_same_size_on_the_screen_from_any_distance(float distance)
    {
        // Level with the entity and straight in front of it, so x is seen exactly from its side.
        var camera = new Camera(new Vector3(0f, 0f, distance), Vector3.Zero, 1f);

        var (from, to) = MoveHandle.Arrow(camera, Screen.Y, AtOrigin, 0)!.Value;

        Assert.Equal(MoveHandle.ArrowLength, Vector2.Distance(camera.Pixel(from, Screen)!.Value, camera.Pixel(to, Screen)!.Value), 1);
    }

    [Theory]
    [InlineData(4f)]
    [InlineData(90f)]
    public void Is_as_big_and_held_as_well_in_a_view_without_perspective(float size)
    {
        var camera = Camera.Orthographic(new Vector3(0f, 0f, 50f), Vector3.Zero, size);

        var (from, to) = MoveHandle.Arrow(camera, Screen.Y, AtOrigin, 0)!.Value;
        var end = camera.Pixel(to, Screen)!.Value;

        Assert.Equal(MoveHandle.ArrowLength, Vector2.Distance(camera.Pixel(from, Screen)!.Value, end), 1);
        Assert.Equal(0, MoveHandle.At(camera, Screen, AtOrigin, end));
        Assert.Equal(to.X, MoveHandle.Along(Vector3.Zero, Vector3.UnitX, camera.Ray(end, Screen))!.Value, 2);
        Assert.Null(MoveHandle.Arrow(camera, Screen.Y, AtOrigin, 2));
    }

    [Fact]
    public void Leaves_out_an_arrow_that_points_at_the_camera_and_all_of_them_behind_it()
    {
        var camera = new Camera(new Vector3(0f, 0.5f, 10f), Vector3.Zero, 1f);

        Assert.Null(MoveHandle.Arrow(camera, Screen.Y, AtOrigin, 2));
        Assert.NotNull(MoveHandle.Arrow(camera, Screen.Y, AtOrigin, 0));
        Assert.NotNull(MoveHandle.Arrow(camera, Screen.Y, AtOrigin, 1));

        var behind = AtOrigin with { Origin = new Vector3(0f, 0f, 20f) };
        Assert.Null(MoveHandle.Arrow(camera, Screen.Y, behind, 0));
        Assert.Null(MoveHandle.At(camera, Screen, behind, Screen / 2f));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Finds_the_arrow_a_point_is_on_and_none_a_little_further_off(int axis)
    {
        var (from, to) = MoveHandle.Arrow(Camera, Screen.Y, AtOrigin, axis)!.Value;
        var middle = Pixel(Vector3.Lerp(from, to, 0.6f));
        var along = Vector2.Normalize(Pixel(to) - Pixel(from));
        var aside = new Vector2(-along.Y, along.X);

        Assert.Equal(axis, MoveHandle.At(Camera, Screen, AtOrigin, middle));
        Assert.Equal(axis, MoveHandle.At(Camera, Screen, AtOrigin, middle + aside * (MoveHandle.Reach - 1f)));
        Assert.Null(MoveHandle.At(Camera, Screen, AtOrigin, middle + aside * (MoveHandle.Reach + 1f)));
        Assert.Null(MoveHandle.At(Camera, Screen, AtOrigin, Pixel(to) + along * (MoveHandle.Reach + 1f)));
    }

    [Fact]
    public void Finds_where_an_axis_comes_nearest_to_a_line_of_sight()
    {
        // Straight at the point three along the axis, and then over the point five along it, a unit above.
        Assert.Equal(3f, MoveHandle.Along(new Vector3(1f, 0f, 0f), Vector3.UnitX, new Ray(new Vector3(4f, 0f, 9f), -Vector3.UnitZ))!.Value, 4);
        Assert.Equal(-6f, MoveHandle.Along(new Vector3(1f, 0f, 0f), Vector3.UnitX, new Ray(new Vector3(-5f, 1f, 9f), -Vector3.UnitZ))!.Value, 4);

        var point = new Vector3(0f, 2.5f, 0f);
        var sight = Camera.Ray(Pixel(point), Screen);
        Assert.Equal(2.5f, MoveHandle.Along(Vector3.Zero, Vector3.UnitY, sight)!.Value, 3);
    }

    [Fact]
    public void Finds_no_place_along_an_axis_that_runs_with_the_line_of_sight_or_meets_it_behind_the_camera()
    {
        var eye = new Vector3(0f, 1f, 10f);
        Ray Towards(Vector3 point) => new(eye, Vector3.Normalize(point - eye));

        Assert.Null(MoveHandle.Along(Vector3.Zero, Vector3.UnitZ, new Ray(eye, -Vector3.UnitZ)));
        Assert.Null(MoveHandle.Along(Vector3.Zero, Vector3.UnitZ, Towards(new Vector3(0f, 0f, -30f))));

        // Above the horizon the axis runs to, the two only meet behind the eye.
        Assert.Null(MoveHandle.Along(Vector3.Zero, Vector3.UnitZ, Towards(new Vector3(0f, 5f, 0f))));
        Assert.Equal(-5f, MoveHandle.Along(new Vector3(0f, -2f, 0f), Vector3.UnitZ, Towards(new Vector3(0f, -2f, -5f)))!.Value, 3);
    }

    [Fact]
    public void Never_sends_an_entity_further_than_ten_times_its_distance_from_the_camera()
    {
        var eye = new Vector3(0f, 3f, 10f);
        float far = Vector3.Distance(eye, Vector3.Zero) / MoveHandle.EndOn;
        for (int i = 0; i <= 1000; i++)
        {
            // From straight down to straight up, right across the way the axis runs.
            float pitch = -MathF.PI / 2f + MathF.PI * i / 1000f;
            var sight = new Ray(eye, new Vector3(0f, MathF.Sin(pitch), -MathF.Cos(pitch)));
            if (MoveHandle.Along(Vector3.Zero, Vector3.UnitZ, sight) is { } along)
            {
                Assert.InRange(along, -far, far);
            }
        }
    }
}
