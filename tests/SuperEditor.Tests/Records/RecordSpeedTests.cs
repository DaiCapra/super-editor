using System.Diagnostics;
using Super;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Records;

/// <summary>How long an edit takes to show. These run while no other test does, as a busy machine makes them slow.</summary>
[Collection(ProgramsStartedForReal.Name)]
public class RecordSpeedTests
{
    [Fact]
    public void An_edit_in_a_table_of_a_thousand_records_stays_within_100_ms()
    {
        using var host = RecordHost.Start("items/axe", before: project =>
        {
            for (int i = 0; i < 1000; i++)
            {
                project.WriteFile($"content/items/item-{i}.json", $$"""{ "id": "item-{{i}}", "name": "Item {{i}}", "kind": "tool", "model": "props/log.glb", "weight": {{i % 17}}.5 }""");
            }
        });
        host.Click("sort:name");
        Assert.Equal(1005, host.Records.InCatalog.Count(listed => listed.Readable));

        // The best of a few, as other tests run at the same time.
        double best = double.MaxValue;
        for (int i = 0; i < 6; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Assert.True(host.Run.Game.Commands.Run($"set items/axe weight {i + 20}").Ok);
            host.Run.Ticks(1);
            best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        Assert.Equal("25", host.Value("weight"));
        Assert.True(best < 100, $"It took {best:0} ms.");
    }

    [Fact]
    public void An_edit_in_a_form_with_200_fields_shows_within_a_tenth_of_a_second()
    {
        string fields = string.Join(",", Enumerable.Range(0, 200).Select(i => $$""" "f{{i}}": { "type": "number", "default": 0, "minimum": 0, "maximum": 10 } """));
        using var host = RecordHost.StartOn("big/one", """{ "id": "one", "f0": 1 }""",
            schema: $$"""{ "type": "object", "properties": { "id": { "type": "string" }, {{fields}} } }""");
        host.Enter("f0", "2");
        host.Type("f0", "3");

        var best = TimeSpan.MaxValue;
        for (int i = 4; i < 9; i++)
        {
            host.Type("f0", i.ToString());
            var clock = Stopwatch.StartNew();
            host.Run.Input.Press(Key.Enter);
            host.Run.Ticks(2);
            best = clock.Elapsed < best ? clock.Elapsed : best;
            Assert.Equal(i.ToString(), host.Value("f0"));
        }

        Assert.True(best < TimeSpan.FromMilliseconds(100), $"It took {best.TotalMilliseconds:0} ms.");
    }
}
