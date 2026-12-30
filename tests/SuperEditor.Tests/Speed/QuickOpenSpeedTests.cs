using SuperEditor.Palette;
using SuperEditor.Tests.Palette;
using SuperEditor.Tests.Play;
using Xunit.Abstractions;

namespace SuperEditor.Tests.Speed;

/// <summary>
/// The palette's speed budget, timed in a class of its own: these run while no other test does, as those would slow them down.
/// </summary>
[Collection(ProgramsStartedForReal.Name)]
public sealed class QuickOpenSpeedTests(ITestOutputHelper output) : IDisposable
{
    private readonly TempProject _project = new();

    public void Dispose() => _project.Dispose();

    private CommandPaletteState Shown(string query, params string[] files) => QuickOpenTests.Shown(_project, query, files);

    /// <summary>Every one of the files fits these letters. The limit is half of what an edit can take, and far more than it needs.</summary>
    [Fact]
    public void A_letter_finds_5000_files_within_50_ms()
    {
        var palette = Shown("", [.. Enumerable.Range(0, 5000).Select(i => $"textures/set-{i % 50}/tile-{i}.png")]);

        SpeedBudget.Keeps(
            output,
            TimeSpan.FromMilliseconds(50),
            round => palette.Search(round % 2 == 0 ? "t" : "ti"),
            _ => Assert.Equal(5000, palette.Matches.OfType<FileMatch>().Count()));
    }
}
