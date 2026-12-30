using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>How fast something may be flung, and what shows of it before.</summary>
public class FlingTests
{
    /// <summary>Draws a handle at (1, 0, 0) with a fling, seen from ten units in front of it.</summary>
    private sealed class Drawing : IGame
    {
        public Fling Fling { get; set; }

        public void Update(GameTime time)
        {
        }

        public void Draw(View view) => SceneHandle.Draw(
            view.Debug, new Camera(new Vector3(1f, 0f, 10f), new Vector3(1f, 0f, 0f)), new HandlePlace(new Vector3(1f, 0f, 0f), Matrix4x4.Identity), new HandleLook(400f, Lit: null, Fling: Fling));
    }

    /// <summary>The lines of the fling, which are the only ones this thick.</summary>
    private static DebugLine[] Drawn(Fling fling)
    {
        using var run = HeadlessGame.Create<Drawing>(1);
        run.Game.Fling = fling;
        run.Ticks(1);
        return [.. run.Debug.Lines.ToArray().Where(line => line.Look.Thickness == 4f)];
    }

    [Fact]
    public void Shows_the_first_quarter_of_a_second_of_the_flight()
    {
        var lines = Drawn(new Fling(new Vector3(0f, 8f, 0f), Vector3.Zero));

        Assert.Equal(new Vector3(1f, 0f, 0f), lines[0].From);
        Assert.Equal(new Vector3(1f, 2f, 0f), lines[0].To);
        Assert.Equal(3, lines.Length);
    }

    [Fact]
    public void Shows_how_far_it_turns_in_a_quarter_of_a_second_round_its_axis()
    {
        var lines = Drawn(new Fling(Vector3.Zero, new Vector3(0f, 0f, MathF.Tau)));

        var from = Vector3.Normalize(lines[0].From - Vector3.UnitX);
        var to = Vector3.Normalize(lines[^1].To - Vector3.UnitX);
        AssertNear(Vector3.UnitZ, Vector3.Cross(from, to), within: 1e-3f);
    }

    [Fact]
    public void Is_none_for_what_hardly_moves_and_never_faster_than_the_most()
    {
        Assert.Null(Fling.Of(new Vector3(0.05f, 0f, 0f), new Vector3(0f, 0.05f, 0f)));
        Assert.Equal(new Vector3(0f, 0f, -3f), Fling.Of(new Vector3(0f, 0f, -3f), Vector3.Zero)!.Value.Velocity);
        AssertNear(new Vector3(30f, 40f, 0f), Fling.Of(new Vector3(300f, 400f, 0f), Vector3.Zero)!.Value.Velocity, within: 1e-3f);
        AssertNear(new Vector3(0f, 40f, 0f), Fling.Of(Vector3.Zero, new Vector3(0f, 900f, 0f))!.Value.Spin, within: 1e-3f);
    }
}
