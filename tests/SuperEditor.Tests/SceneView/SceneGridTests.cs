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
}
