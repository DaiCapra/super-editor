using System.Numerics;
using Super;
using SuperEditor.SceneView;
using SuperEditor.Tests.Play;
using SuperEditor.Tests.SceneView;
using Xunit.Abstractions;
using static SuperEditor.Tests.SceneView.SceneViewHost;

namespace SuperEditor.Tests.Speed;

/// <summary>The scene view's icons against their speed budget. These run while no other test does, as those would slow them down.</summary>
[Collection(ProgramsStartedForReal.Name)]
public class SceneIconSpeedTests(ITestOutputHelper output)
{
    /// <summary>All of them are in view, and the picture is drawn anew for each step of the camera, twice here: this run draws what the view does.</summary>
    [Fact]
    public void Turns_the_camera_round_5000_of_them_in_a_small_part_of_a_frame()
    {
        string bells = string.Join(",\n", Enumerable.Range(0, 5000).Select(i =>
            $"\"bell-{i}\": {{ \"transform\": {{ \"position\": [{i % 100 - 50}, 0, {i / 100 - 25}] }}, \"sound\": {{}} }}"));
        using var host = StartBare(yard: "{ \"entities\": { " + bells + " } }");
        host.Camera.LookAt(Vector3.Zero, 200f);

        SpeedBudget.Keeps(
            output,
            TimeSpan.FromMilliseconds(16),
            round =>
            {
                host.Camera.Yaw = round * 0.01f;
                host.Run.Ticks(1);
            },
            _ =>
            {
                // Only the nearest are whole, and the others are dots.
                Assert.Equal(SceneIcons.Most * SceneIconTests.Sound.Lines.Count, SceneIconTests.Drawn(host).Length);
                Assert.Equal(5000 - SceneIcons.Most, host.Run.Debug.Lines.ToArray().Count(line => line.Look == new DebugLook(Thickness: 5f)));
            });
    }
}
