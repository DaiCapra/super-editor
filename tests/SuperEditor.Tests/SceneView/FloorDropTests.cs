using System.Numerics;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>Where entities land when they're put on the floor.</summary>
public sealed class FloorDropTests : IDisposable
{
    /// <summary>
    /// A room of Super's own shapes, whose size is known without a build. A cube is one unit wide round its middle, and the
    /// table's top is at one.
    /// </summary>
    private const string Room = """
        {
          "entities": {
            "table": { "transform": { "position": [0, 0.5, 0], "scale": [4, 1, 4] }, "model": "cube" },
            "over-table": { "transform": { "position": [1, 5, 1] }, "model": "cube" },
            "higher": { "transform": { "position": [1.2, 9, 1] }, "model": "cube" },
            "over-ground": { "transform": { "position": [10, 5, 0] }, "model": "cube" },
            "beside-table": { "transform": { "position": [2.5, 5, 0] }, "model": "cube" },
            "sunk": { "transform": { "position": [20, 0.1, 0] }, "model": "cube" },
            "in-table": { "transform": { "position": [-1, 1.2, 0] }, "model": "cube" },
            "under-table": { "transform": { "position": [0, 0.2, 0], "scale": 0.1 }, "model": "cube" },
            "tipped": { "transform": { "position": [30, 5, 0], "rotation": [0, 0, 45] }, "model": "cube" },
            "lamp": {
              "transform": { "position": [40, 5, 0] },
              "model": "cube",
              "children": { "cord": { "transform": { "position": [0, -2, 0], "scale": 0.5 }, "model": "cube" } },
            },
            "spawn": { "transform": { "position": [1, 3, -1] } },
            "crane": {
              "transform": { "position": [50, 10, 0], "rotation": [0, 0, 90], "scale": 2 },
              "children": { "load": { "transform": { "position": [1, 0, 0] }, "model": "cube" } },
            },
            "rug": { "transform": { "position": [0, 0.25, 200], "scale": 100 }, "model": "plane" },
            "on-rug": { "transform": { "position": [10, 3, 240] }, "model": "cube" },
            "in-rug": { "transform": { "position": [20, 0.5, 240] }, "model": "cube" },
            "note": { "text": "Fragile" },
          },
        }
        """;

    private readonly TempProject _project = TempProject.Yard(Room);
    private readonly SceneSession _session;

    public FloorDropTests() => _session = _project.Open();

    public void Dispose() => _project.Dispose();

    private IReadOnlyDictionary<string, TransformValues> Drop(params string[] paths) => FloorDrop.Of(_session.Whole!, _session.Placed, paths);

    private Vector3 Dropped(string path) => Assert.Single(Drop(path)).Value.Position;

    [Theory]
    [InlineData("over-table", 1f, 1.5f, 1f)]
    [InlineData("over-ground", 10f, 0.5f, 0f)]
    [InlineData("beside-table", 2.5f, 0.5f, 0f)]
    [InlineData("sunk", 20f, 0.5f, 0f)]
    [InlineData("in-table", -1f, 1.5f, 0f)]
    [InlineData("under-table", 0f, 0.05f, 0f)]
    [InlineData("on-rug", 10f, 0.75f, 240f)]
    [InlineData("in-rug", 20f, 0.75f, 240f)]
    public void Rests_the_bottom_on_the_top_of_what_is_below_or_on_the_ground(string path, float x, float y, float z)
    {
        AssertNear(new Vector3(x, y, z), Dropped(path));
    }

    [Fact]
    public void Rests_a_turned_thing_on_its_lowest_corner()
    {
        AssertNear(new Vector3(30f, MathF.Sqrt(0.5f), 0f), Dropped("tipped"));
    }

    [Fact]
    public void Counts_what_is_under_the_entity_as_part_of_it()
    {
        // The cord's bottom is 2.25 under the lamp's middle.
        AssertNear(new Vector3(40f, 2.25f, 0f), Dropped("lamp"));
    }

    [Fact]
    public void Puts_the_place_itself_of_something_with_nothing_to_see_on_the_floor()
    {
        AssertNear(new Vector3(1f, 1f, -1f), Dropped("spawn"));
    }

    [Fact]
    public void Goes_straight_down_under_a_parent_that_is_turned_and_bigger()
    {
        // The crane's x points up, and the load on it is two units wide with its middle at twelve.
        AssertNear(new Vector3(-4.5f, 0f, 0f), Dropped("crane/load"));
    }

    [Fact]
    public void Lands_selected_things_on_each_other_and_leaves_out_what_is_there_already()
    {
        var dropped = Drop("higher", "over-table", "note", "table");

        Assert.Equal(["higher", "over-table"], dropped.Keys);
        AssertNear(new Vector3(1f, 1.5f, 1f), dropped["over-table"].Position);
        AssertNear(new Vector3(1.2f, 2.5f, 1f), dropped["higher"].Position);
    }

    [Fact]
    public void Rests_on_a_slope_where_that_is_highest_under_the_thing()
    {
        // The slope goes up to the right through four, so it's at four and a half under the crate's right side.
        _project.Write("yard", """
            {
              "entities": {
                "ramp": { "transform": { "position": [0, 4, 0], "rotation": [0, 0, 45], "scale": [10, 1, 10] }, "model": "plane" },
                "crate": { "transform": { "position": [0, 9, 0] }, "model": "cube" },
              },
            }
            """);
        _session.Reload();

        AssertNear(new Vector3(0f, 5f, 0f), Dropped("crate"), within: 5e-3f);
    }

    [Fact]
    public void Writes_one_command_for_all_of_them_and_none_for_nothing()
    {
        _session.SelectSeveral(["over-ground", "sunk"]);
        Assert.Equal("""scene arrange yard {"over-ground": {"position": [10, 0.5, 0]}, "sunk": {"position": [20, 0.5, 0]}}""", FloorDrop.Command(_session));

        _session.Select("sunk");
        Assert.Equal("scene set yard sunk transform.position [20, 0.5, 0]", FloorDrop.Command(_session));

        foreach (string? path in new[] { "table", "note", null })
        {
            _session.Select(path);
            Assert.Null(FloorDrop.Command(_session));
        }
    }
}
