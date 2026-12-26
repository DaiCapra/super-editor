using System.Numerics;
using SuperEditor.Scenes;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.SceneView;

/// <summary>The command that a drag or a drop to the floor sends.</summary>
public sealed class SceneArrangementTests : IDisposable
{
    private readonly TempProject _project = TempProject.YardWithLamp("""
        {
          "entities": {
            "crate": { "transform": { "position": [1, 0, 0], "scale": 2 } },
            "big box": { "transform": { "scale": [1, 1, 1] } },
            "lamp": { "scene": "props/lamp" },
          },
        }
        """);

    private readonly SceneSession _session;

    public SceneArrangementTests() => _session = _project.Open();

    public void Dispose() => _project.Dispose();

    private TransformValues Values(string path) => SceneTransform.Values(_session.Whole!.Scene.Find(path)!)!.Value;

    private string? Command(params (string Path, TransformValues Values)[] transforms) =>
        SceneArrangement.Command("yard", _session.Whole!, transforms.ToDictionary(one => one.Path, one => one.Values));

    [Fact]
    public void Sets_the_position_of_one_entity_and_arranges_anything_else()
    {
        var moved = Values("crate") with { Position = new Vector3(2f, 0f, 0f) };

        Assert.Equal("scene set yard crate transform.position [2, 0, 0]", Command(("crate", moved)));
        Assert.Equal(
            """scene arrange yard {"crate": {"position": [2, 0, 0], "rotation": [0, 90, 0]}}""",
            Command(("crate", moved with { Rotation = new Vector3(0f, 90f, 0f) })));
        Assert.Equal(
            """scene arrange yard {"crate": {"position": [2, 0, 0]}, "big box": {"rotation": [0, 0, 5]}}""",
            Command(("crate", moved), ("big box", TransformValues.Unchanged with { Rotation = new Vector3(0f, 0f, 5f) })));
    }

    [Fact]
    public void Names_only_what_changes_also_of_what_another_scene_has()
    {
        var lamp = Values("lamp");

        Assert.Equal("""scene arrange yard {"lamp": {"scale": 3}}""", Command(("lamp", lamp with { Scale = new Vector3(3f) }), ("crate", Values("crate"))));
        Assert.Null(Command(("lamp", lamp)));
        Assert.Null(Command(("nobody", lamp)));
        Assert.Null(Command());
    }

    [Theory]
    [InlineData("crate", 3f, 3f, 3f, "3")]
    [InlineData("crate", 3f, 2f, 2f, "[3, 2, 2]")]
    [InlineData("big box", 3f, 3f, 3f, "[3, 3, 3]")]
    public void Writes_a_scale_as_one_number_where_the_file_does_and_it_can_be(string path, float x, float y, float z, string expected)
    {
        string? command = Command((path, Values(path) with { Scale = new Vector3(x, y, z) }));

        Assert.EndsWith("{\"scale\": " + expected + "}}", command);
    }
}
