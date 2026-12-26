using System.Numerics;
using Super;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.SceneView;

public class SceneGridTests
{
    [Theory]
    [InlineData(0.5f, 0.1f)]
    [InlineData(3f, 1f)]
    [InlineData(12f, 1f)]
    [InlineData(29f, 1f)]
    [InlineData(31f, 10f)]
    [InlineData(400f, 100f)]
    public void Spaces_its_lines_further_apart_the_further_away_the_camera_is(float distance, float step)
    {
        Assert.Equal(step, SceneGrid.StepFor(distance), 4);
    }

    [Theory]
    [InlineData(CameraView.Perspective, 1)]
    [InlineData(CameraView.Top, 1)]
    [InlineData(CameraView.Front, 2)]
    [InlineData(CameraView.Back, 2)]
    [InlineData(CameraView.Right, 0)]
    [InlineData(CameraView.Left, 0)]
    public void Lies_on_the_floor_or_on_the_plane_that_a_view_from_the_side_faces(CameraView view, int across)
    {
        using var host = SceneViewHost.StartBare(yard: """{ "entities": {} }""");
        host.Camera.LookAt(new Vector3(3f, 2f, -4f), 10f);
        host.Camera.LookFrom(view);
        host.Run.Ticks(1);

        var lines = host.Run.Debug.Lines.ToArray();
        Assert.Equal(2 * (2 * SceneGrid.Reach + 1), lines.Length);
        Assert.All(lines, line => Assert.Equal((0f, 0f), (line.From[across], line.To[across])));

        // The two of the world's axes that lie in it go through its zero in their colours.
        foreach (int axis in new[] { 0, 1, 2 }.Where(axis => axis != across))
        {
            int other = 3 - axis - across;
            var line = Assert.Single(lines, line => line.From[axis] != line.To[axis] && line.From[other] == 0f);
            Assert.Equal(AxisColors.Of(axis) with { A = line.Color.A }, line.Color);
        }
    }
}
