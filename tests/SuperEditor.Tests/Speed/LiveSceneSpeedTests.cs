using SuperEditor.Live;
using SuperEditor.Tests.Live;
using SuperEditor.Tests.Play;
using Xunit.Abstractions;

namespace SuperEditor.Tests.Speed;

[Collection(ProgramsStartedForReal.Name)]
public class LiveSceneSpeedTests(ITestOutputHelper output)
{
    private readonly LiveWorld _world = new();
    private long _tick;

    private LiveScene Told(params string[] lines)
    {
        var scene = new LiveScene(_world);
        foreach (string line in lines.Append($"tick {++_tick}"))
        {
            _world.Read(line);
        }

        scene.Update();
        return scene;
    }

    /// <summary>
    /// A game can send them 60 times a second, so this has to fit in a small part of a frame's 16 ms. It goes on for as
    /// long as the editor shows the game, so what's timed is the code as .NET has it after the first second.
    /// </summary>
    [Fact]
    public void Follows_5000_entities_that_all_move_in_a_small_part_of_a_frame()
    {
        const int count = 5000;
        const int warmUp = 100;
        var scene = Told([.. Enumerable.Range(0, count).SelectMany(i => (string[])
        [
            $"spawn #{i}.0", LiveSceneTests.At($"#{i}.0", $"[{i},0,0]"), $$"""set #{{i}}.0 model {"value":"models/enemy-{{i % 20}}.glb"}""", $$"""set #{{i}}.0 health {"amount":4}""",
            .. (string[])(i % 5 == 0 ? [] : [LiveSceneTests.Under($"#{i}.0", $"#{i - i % 5}.0")]),
        ])]);
        int shape = scene.Shape;
        for (int i = 0; i < warmUp; i++)
        {
            MoveAll(-1 - i);
            scene.Update();
        }

        SpeedBudget.Keeps(
            output,
            TimeSpan.FromMilliseconds(10),
            _ => scene.Update(),
            round =>
            {
                Assert.Equal(shape, scene.Shape);
                Assert.Equal(round + 0.125f, scene.Find("#5.0")!.Local.Position.Y);
            },
            before: MoveAll);

        void MoveAll(int round)
        {
            foreach (string line in Enumerable.Range(0, count).Select(i => LiveSceneTests.At($"#{i}.0", $"[{i}.375,{round}.125,-12.0625]")).Append($"tick {++_tick}"))
            {
                _world.Read(line);
            }
        }
    }
}
