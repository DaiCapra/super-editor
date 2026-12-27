using System.Numerics;
using Super;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.Commands;

/// <summary>Putting a camera of a scene somewhere and having it look at a point.</summary>
public class SceneAimTests() : ProjectTests(TempProject.With(("yard", Yard)))
{
    private const string Yard = """
        {
          "entities": {
            "plain": { "transform": { "position": [1, 0, 0] }, "camera": { "position": [0, 0, 0], "target": [0, 0, -5] } },
            "nowhere": { "transform": { "position": [0, 0, 6] }, "camera": { "position": [0, 0, 0], "target": [0, 0, 0] } },
            "offset": { "transform": { "rotation": [10, 20, 30], "scale": [2, 1, 3] }, "camera": { "position": [0, 2, 1], "target": [3, 1, -2] } },
            "bare": { "camera": { "position": [0, 6, 7], "target": [0, 1, 0] } },
            "cart": {
              "transform": { "position": [4, 1, 2], "rotation": [0, 90, 20], "scale": 2 },
              "children": {
                "rider": { "transform": {}, "camera": { "position": [0, 1, 0], "target": [0, 1, 4] } },
                "driver": { "camera": { "position": [0, 1, 0], "target": [0, 1, 4] } },
              },
            },
            "flat": { "transform": { "scale": 0 }, "camera": { "position": [0, 0, 0], "target": [0, 0, -5] }, "children": { "under": { "camera": { "position": [0, 0, 0], "target": [0, 0, -5] } } } },
            "door": { "transform": {} },
          },
        }

        """;

    private Camera Seen(string path)
    {
        var session = Project.Open();
        Assert.Null(StartView.Apply(session, view: null, camera: path));
        return session.Camera.Current;
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("nowhere")]
    [InlineData("offset")]
    [InlineData("bare")]
    [InlineData("cart/rider")]
    [InlineData("cart/driver")]
    public void It_is_there_and_looks_that_way_wherever_its_entity_is_and_one_undo_takes_it_back(string path)
    {
        foreach (var (from, to) in new[] { ("0,6,8", "0,1,0"), ("-3,2.5,-4", "2,3,1"), ("5,9,5", "5,0,5"), ("1,0,1", "1,7,1") })
        {
            var commands = Project.Commands();
            Assert.Equal($"yard: {path} looks from {from} at {to}.", commands.Does($"scene aim yard {path} {from} {to}").Text);

            var (eye, target) = (Vector(from), Vector(to));
            var seen = Seen(path);
            AssertNear(eye, seen.Position, 5e-3f);
            AssertNear(Vector3.Normalize(target - eye), Vector3.Normalize(seen.Target - seen.Position), 2e-3f);

            commands.Does("undo");
            Assert.Equal(Yard, Project.Read("yard"));
        }

        static Vector3 Vector(string text) => text.Split(',').Select(number => float.Parse(number, System.Globalization.CultureInfo.InvariantCulture)).ToArray() is [var x, var y, var z] ? new(x, y, z) : default;
    }

    [Fact]
    public void Turns_the_entity_and_leaves_the_camera_as_it_is()
    {
        Project.Commands().Does("scene aim yard plain 0,5,5 0,0,0");

        Assert.Equal(
            Yard.Replace("""{ "position": [1, 0, 0] }""", """{ "position": [0, 5, 5], "rotation": [-45, 0, 0] }"""),
            Project.Read("yard"));
    }

    [Fact]
    public void A_camera_that_looks_at_the_point_it_is_at_gets_a_way_to_look()
    {
        Project.Commands().Does("scene aim yard nowhere 0,0,9 0,0,2");

        Assert.Equal(
            Yard.Replace("""[0, 0, 6] }, "camera": { "position": [0, 0, 0], "target": [0, 0, 0] }""", """[0, 0, 9] }, "camera": { "position": [0, 0, 0], "target": [0, 0, -7] }"""),
            Project.Read("yard"));
    }

    [Fact]
    public void One_with_no_transform_has_its_own_points_changed()
    {
        Project.Commands().Does("scene aim yard bare 1,2,3 4,5,6");

        Assert.Equal(Yard.Replace("\"position\": [0, 6, 7], \"target\": [0, 1, 0]", "\"position\": [1, 2, 3], \"target\": [4, 5, 6]"), Project.Read("yard"));
    }

    [Fact]
    public void Says_so_when_it_looks_that_way_already() => Project.ChangesNothing(commands =>
        Assert.Equal("yard: plain looks that way already.", commands.Does("scene aim yard plain 1,0,0 1,0,-9").Text));

    [Theory]
    [InlineData("door 0,1,2 0,0,0", """yard: door has no camera to aim. scene set yard door camera { "position": [0, 0, 0], "target": [0, 0, -5] } gives it one.""")]
    [InlineData("flat 0,1,2 0,0,0", "yard: flat is scaled to nothing the way its camera looks, so it can't be aimed. Give its transform another scale.")]
    [InlineData("flat/under 0,1,2 0,0,0", "yard: flat/under is under something that's scaled to nothing, so it can't be put anywhere.")]
    [InlineData("plain 0,1,2 0,1,2", "The camera can't look at the point it's at. The second point is what it looks at.")]
    public void Refuses_with_why_and_changes_nothing(string arguments, string why) => Project.RefusesAndChangesNothing($"scene aim yard {arguments}", why);
}
