using System.Numerics;
using Super;
using SuperEditor.Commands;
using SuperEditor.Records;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>What the components of the selected entities cover, as shapes in the world.</summary>
public class ComponentShapesTests
{
    /// <summary>What the game says of its own components: an alarm that has a radius, and an area with a box that isn't written.</summary>
    private const string Schema = """
        {
          "$defs": {
            "components": {
              "alarm": {
                "type": "object",
                "properties": {
                  "reach": { "type": "number", "default": 3, "x-super": { "shape": "radius" } },
                  "volume": { "type": "number" }
                },
                "additionalProperties": false
              },
              "area": {
                "type": "object",
                "properties": { "size": { "type": "array", "x-super": { "shape": "box" } } },
                "additionalProperties": false
              }
            }
          }
        }
        """;

    /// <summary>A place that's turned a quarter to the left, so x goes away from the camera, and twice its size.</summary>
    private const string Turned = """ "transform": { "position": [1, 2, 3], "rotation": [0, 90, 0], "scale": 2 } """;

    /// <summary>The shapes that show with these entities of a scene selected.</summary>
    private static IReadOnlyList<PlacedShape> Shapes(string yard, params string[] selected)
    {
        using var project = TempProject.YardWithLamp(yard);
        project.WriteFile(Path.Combine(project.Root, "content", ".schemas", "scenes.schema.json"), Schema);
        var session = project.Open();
        session.SelectSeveral(selected);
        var hints = new ShapeHints(new RecordFolder(ProjectFolder.Of(session.Folder!)));
        hints.Refresh();
        var shapes = new SelectedShapes(hints);
        shapes.Update(session.Placed, session.Selection, tried: null);
        return shapes.Shown;
    }

    private static string One(string components) => "{ \"entities\": { \"it\": { " + components + " } } }";

    /// <summary>The one shape of an entity with these components.</summary>
    private static SceneShape Shape(string components) => Assert.Single(Shapes(One(components), "it")).Shape;

    [Fact]
    public void A_point_lights_ball_is_as_big_as_its_range_however_its_entity_is_scaled()
    {
        var ball = Assert.IsType<BallShape>(Shape(Turned + """, "pointLight": { "range": 5, "position": [1, 0, 0] }"""));

        AssertNear(new Vector3(1f, 2f, 1f), ball.Center, 1e-3f);
        Assert.Equal(5f, ball.Radius, 3);
        Assert.Equal(6, ball.Grips.Count);
        Assert.All(ball.Grips, grip =>
        {
            Assert.Equal(("range", null, 5f), (grip.Field, grip.Element, grip.Number));
            Assert.Equal(1f, grip.PerUnit, 3);
            AssertNear(ball.Center + grip.Way * 5f, grip.At, 1e-3f);
        });
    }

    [Fact]
    public void A_spot_lights_cone_goes_the_way_it_points()
    {
        var cone = Assert.IsType<ConeShape>(Shape(Turned + """, "spotLight": { "range": 8, "outerAngle": 30 }"""));
        AssertNear(new Vector3(1f, 2f, 3f), cone.Tip);
        AssertNear(Vector3.UnitX, cone.Forward, 1e-3f);
        Assert.Equal(8f, cone.Range);
        Assert.Equal(MathF.PI / 6f, cone.Angle, 4);

        var down = Assert.IsType<ConeShape>(Shape(""" "transform": {}, "spotLight": { "range": 8, "outerAngle": 30, "direction": [0, -2, 0] }"""));
        AssertNear(-Vector3.UnitY, down.Forward);
        AssertNear(new Vector3(0f, -8f, 0f), Assert.Single(down.Grips).At);
    }

    [Fact]
    public void A_box_collider_is_scaled_with_its_entity()
    {
        var box = Assert.IsType<BoxShape>(Shape(Turned + """, "collider": { "shape": "box", "size": [1, 3, 2], "offset": [0, 1, 0] }"""));

        AssertNear(new Vector3(1f, 4f, 3f), box.Box.Translation, 1e-3f);
        AssertNear(new Vector3(1f, 4f, 2f), Vector3.Transform(new Vector3(0.5f, 0f, 0f), box.Box), 1e-3f);
        Assert.Equal(6, box.Grips.Count);

        // The entity is twice its size, so its side goes out as fast as the file's number grows.
        var side = box.Grips[0];
        AssertNear(new Vector3(1f, 4f, 2f), side.At, 1e-3f);
        AssertNear(-Vector3.UnitZ, side.Way, 1e-3f);
        Assert.Equal(1f, side.PerUnit, 3);
        Assert.Equal("[1.5, 3, 2]", side.Json(1.5f));
    }

    [Fact]
    public void Round_colliders_are_scaled_the_same_all_round()
    {
        var ball = Assert.IsType<BallShape>(Shape(""" "transform": { "scale": [1, 2, 3] }, "collider": { "shape": "ball", "radius": 0.5, "offset": [0, 1, 0] }"""));
        Assert.Equal(1f, ball.Radius, 3);
        AssertNear(new Vector3(0f, 2f, 0f), ball.Center, 1e-3f);

        var capsule = Assert.IsType<CapsuleShape>(Shape(""" "transform": { "position": [0, 1, 0] }, "collider": { "shape": "capsule", "radius": 0.3, "height": 1.8 }"""));
        AssertNear(new Vector3(0f, 1.3f, 0f), capsule.From, 1e-3f);
        AssertNear(new Vector3(0f, 2.5f, 0f), capsule.To, 1e-3f);
        Assert.Equal(["height", "radius", "radius", "radius", "radius"], capsule.Grips.Select(grip => grip.Field));
        AssertNear(new Vector3(0f, 2.8f, 0f), capsule.Grips[0].At, 1e-3f);
    }

    [Fact]
    public void A_trigger_has_another_colour_than_what_things_bump_into()
    {
        const string Ball = """ "transform": {}, "collider": { "shape": "ball", "radius": 1 }""";

        Assert.NotEqual(Shape(Ball).Color, Shape(Ball + """, "trigger": {}""").Color);
    }

    [Fact]
    public void A_camera_shows_what_it_sees_from_where_it_says_it_is()
    {
        var frustum = Assert.IsType<FrustumShape>(Shape(""" "camera": { "position": [0, 6, 8], "target": [0, 1, 0], "fieldOfView": 30 }"""));
        Assert.Equal(new Camera(new Vector3(0f, 6f, 8f), new Vector3(0f, 1f, 0f), float.DegreesToRadians(30f)), frustum.Camera);

        var flat = Assert.IsType<FrustumShape>(Shape(""" "camera": { "position": [0, 6, 8], "target": [0, 1, 0], "size": 12 }"""));
        Assert.Equal(12f, flat.Camera.Size);
    }

    [Theory]
    [InlineData(""" "transform": {}, "pointLight": { "range": 0 }""")]
    [InlineData(""" "transform": {}, "pointLight": { "range": "far" }""")]
    [InlineData(""" "transform": {}, "pointLight": null""")]
    [InlineData(""" "transform": {}, "spotLight": { "range": 5 }""")]
    [InlineData(""" "transform": {}, "collider": { "shape": "model" }""")]
    [InlineData(""" "transform": {}, "collider": { "shape": "box", "size": [1, -1, 1] }""")]
    [InlineData(""" "camera": { "position": [0, 6, 8], "target": [0, 6, 8] }""")]
    [InlineData(""" "transform": {}, "alarm": { "reach": -2 }""")]
    [InlineData(""" "transform": {}, "area": {}""")]
    public void What_says_no_size_has_no_shape(string components) => Assert.Empty(Shapes(One(components), "it"));

    [Fact]
    public void A_games_own_component_has_the_shape_its_schema_says()
    {
        var ball = Assert.IsType<BallShape>(Shape(Turned + """, "alarm": { "reach": 7, "volume": 1 }"""));
        AssertNear(new Vector3(1f, 2f, 3f), ball.Center);
        Assert.Equal(7f, ball.Radius, 3);
        Assert.Equal(3f, Assert.IsType<BallShape>(Shape(""" "transform": {}, "alarm": {}""")).Radius);

        var box = Assert.IsType<BoxShape>(Shape(Turned + """, "area": { "size": [2, 4, 6] }"""));
        AssertNear(new Vector3(1f, 2f, 2f), Vector3.Transform(new Vector3(0.5f, 0f, 0f), box.Box), 1e-3f);
    }

    [Fact]
    public void Shows_those_inside_a_placed_scene_and_not_those_of_a_child()
    {
        const string Yard = """
            {
              "entities": {
                "hall": { "transform": {}, "children": { "lamp": { "transform": {}, "pointLight": { "range": 2 } } } },
                "torch": { "scene": "props/lamp", "transform": { "position": [5, 0, 0] } },
              },
            }
            """;

        Assert.Empty(Shapes(Yard, "hall"));
        Assert.Empty(Shapes(Yard));

        var inside = Assert.Single(Shapes(Yard, "torch"));
        Assert.NotEqual("torch", inside.Key);
        Assert.Equal(6f, Assert.IsType<BallShape>(inside.Shape).Radius, 3);
        Assert.Equal(2, Shapes(Yard, "torch", "hall/lamp").Count);
    }
}
