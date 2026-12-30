using SuperEditor.Live;
using SuperEditor.Tests.Play;
using Xunit.Abstractions;
using static SuperEditor.Tests.Live.LiveSceneViewTests;

namespace SuperEditor.Tests.Speed;

/// <summary>
/// The scene view of the whole editor while the running game shows in it, timed. These run while no other test does,
/// as those would slow them down.
/// </summary>
[Collection(ProgramsStartedForReal.Name)]
public class LiveSceneViewSpeedTests(ITestOutputHelper output)
{
    [Fact]
    public void Follows_5000_moving_entities_in_the_whole_editor()
    {
        const int count = 5000;
        using var editing = new Editing([.. Enumerable.Range(0, count).SelectMany(i => (string[])[$"spawn #{i}.0", At($"#{i}.0", $"[{i % 100},0,{-i / 100}]"), Cube($"#{i}.0")])]);
        Assert.Equal(count, editing.Solids().Length);
        int builds = editing.Picture.Builds;
        int tick = 100;

        SpeedBudget.Keeps(
            output,
            TimeSpan.FromMilliseconds(100),
            _ => editing.Step(2),
            round => Assert.Equal(round + 0.5f, editing.PlaceOf("#7.0").Y),
            before: round =>
            {
                tick++;
                foreach (string line in Enumerable.Range(0, count).Select(i => At($"#{i}.0", $"[{i % 100},{round}.5,{-i / 100}]")).Append($"tick {tick}"))
                {
                    editing.Live.Game.World.Read(new LinkWords(line));
                }
            });
        Assert.Equal(builds, editing.Picture.Builds);
    }
}
