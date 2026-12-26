using System.Numerics;
using Super;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using SuperEditor.Tests.Speed;
using Xunit.Abstractions;
using static SuperEditor.Tests.SceneView.SceneViewHost;

namespace SuperEditor.Tests.SceneView;

/// <summary>What the scene view draws for an entity that shows as an icon, and what a click on it does.</summary>
public class SceneIconTests(ITestOutputHelper output)
{
    private const string Yard = """
        {
          "entities": {
            "bell": { "transform": { "position": [2, 1, 0] }, "sound": {} },
            "behind": { "transform": { "position": [2, 1, 60] }, "sound": {} },
            "wide": { "transform": { "position": [90, 1, 0] }, "sound": {} },
          },
        }
        """;

    private static readonly ComponentIcon Sound = ComponentIcons.All.Single(icon => icon.Component == "sound");

    private static readonly Vector3 Bell = new(2f, 1f, 0f);

    /// <summary>The icons' own lines, without the dark ones under them.</summary>
    private static DebugLine[] Drawn(SceneViewHost<BareView> host) => [.. host.Run.Debug.Lines.ToArray().Where(line => line.Look == new DebugLook(Thickness: 1.6f))];

    [Theory]
    [InlineData(10f)]
    [InlineData(40f)]
    public void Draws_the_one_in_view_as_big_on_the_screen_from_any_distance(float distance)
    {
        using var host = StartBare(yard: Yard);
        host.Camera.LookAt(Bell, distance);
        host.Run.Ticks(1);

        // The other two are too far to the side and behind the camera.
        var lines = Drawn(host);
        Assert.Equal(Sound.Lines.Count, lines.Length);
        var middle = host.OnScreen(Bell);
        Assert.All(Sound.Lines.Zip(lines), pair =>
        {
            var expected = middle + pair.First.From * new Vector2(1f, -1f) * ComponentIcon.Size / 2f;
            Assert.True(Vector2.Distance(expected, host.OnScreen(pair.Second.From)) < 0.5f);
        });
    }

    [Fact]
    public void A_click_selects_it_which_shows_by_its_colour()
    {
        using var host = StartBare(yard: Yard);
        Assert.NotEmpty(Drawn(host));
        Assert.All(Drawn(host), line => Assert.Equal(Sound.Color, line.Color));

        host.ClickAt(Bell);
        host.Run.Ticks(1);

        Assert.Equal("bell", host.Session.Selected);
        Assert.NotEmpty(Drawn(host));
        Assert.All(Drawn(host), line => Assert.NotEqual(Sound.Color, line.Color));
    }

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
                Assert.Equal(SceneIcons.Most * Sound.Lines.Count, Drawn(host).Length);
                Assert.Equal(5000 - SceneIcons.Most, host.Run.Debug.Lines.ToArray().Count(line => line.Look == new DebugLook(Thickness: 5f)));
            });
    }

    [Fact]
    public void Costs_nothing_while_nothing_changes()
    {
        using var host = StartEditor("bell", yard: Yard);
        host.Run.Ticks(LongEnough);

        host.AssertRests();
    }
}
