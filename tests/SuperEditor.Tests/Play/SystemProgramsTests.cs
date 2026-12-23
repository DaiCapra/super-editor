using System.Collections.Concurrent;
using System.Diagnostics;
using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

/// <summary>
/// Programs started for real, as a build and a game are. They run while no other test does: what a program prints is
/// read on threads the tests share, and it's a busy machine and not the editor that would be measured otherwise.
/// </summary>
[Collection(ProgramsStartedForReal.Name)]
public class SystemProgramsTests
{
    [Fact]
    public void Has_everything_a_program_printed_by_the_time_it_says_the_program_ended()
    {
        // The lines come on other threads, a moment after the program is gone. Whoever sees that it ended sums up what
        // it said, so by then all of it has to be there.
        for (int round = 0; round < 5; round++)
        {
            var lines = new ConcurrentQueue<string>();
            var program = new SystemPrograms().Start(
                new ProgramCommand("dotnet", ["--version"], Environment.CurrentDirectory, new Dictionary<string, string?>()),
                lines.Enqueue);

            var clock = Stopwatch.StartNew();
            while (!program.HasExited)
            {
                Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), "dotnet --version didn't end.");
                Thread.Sleep(1);
            }

            Assert.Equal(0, program.ExitCode);
            Assert.Contains(lines, line => line.Length > 0 && char.IsDigit(line[0]));
        }
    }

    [Fact]
    public void Says_so_when_a_program_cant_be_started()
    {
        var command = new ProgramCommand("no-such-program-anywhere", [], Environment.CurrentDirectory, new Dictionary<string, string?>());

        Assert.Throws<ProgramNotStarted>(() => new SystemPrograms().Start(command, _ => { }));
    }
}

/// <summary>The tests that run while no other test does.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class ProgramsStartedForReal
{
    public const string Name = "Programs started for real";
}
