using System.Diagnostics;
using Xunit.Abstractions;

namespace SuperEditor.Tests.Speed;

/// <summary>
/// Times something and compares it with the budget that <c>plans/editor.md</c> gives it. The first time doesn't count, as
/// .NET compiles the code then. After that it's timed several times, and the quickest is what counts: a machine that's
/// busy with something else makes some of them slow, and a slow change all of them. In CI the times are only written
/// down, as its machines are slower and shared with others, but what was timed still has to do what it should.
/// </summary>
internal static class SpeedBudget
{
    /// <summary>How many times count.</summary>
    private const int Rounds = 9;

    /// <summary>Whether this runs in CI. GitHub says so to everything it runs.</summary>
    private static readonly bool InCi = Environment.GetEnvironmentVariable("CI") == "true";

    /// <param name="output">Where the times are written, so the room that's left can be read from a test that passes.</param>
    /// <param name="act">What's timed. It's given the number of the round, to do something else in each.</param>
    /// <param name="check">Looks at whether it did what it should, which isn't timed.</param>
    /// <param name="before">Gets each round ready, which isn't timed either, or null when there's nothing to.</param>
    public static void Keeps(ITestOutputHelper output, TimeSpan budget, Action<int> act, Action<int> check, Action<int>? before = null)
    {
        double first = Time(0);
        double[] times = [.. Enumerable.Range(1, Rounds).Select(Time).Order()];

        string took = $"It took {times[0]:0} ms of the {budget.TotalMilliseconds:0} ms it can take. "
            + $"The middle time was {times[Rounds / 2]:0} ms, the slowest {times[^1]:0} ms, and the first, which doesn't count, {first:0} ms.";
        output.WriteLine(took);
        Assert.True(InCi || times[0] < budget.TotalMilliseconds, took);

        double Time(int round)
        {
            before?.Invoke(round);
            long start = Stopwatch.GetTimestamp();
            act(round);
            double time = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            check(round);
            return time;
        }
    }
}
