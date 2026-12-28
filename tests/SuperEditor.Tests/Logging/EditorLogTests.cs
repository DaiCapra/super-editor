using SuperEditor.Logging;

namespace SuperEditor.Tests.Logging;

public class EditorLogTests
{
    [Fact]
    public void Remembers_the_last_the_editor_or_a_command_said_whatever_the_game_prints_after_it()
    {
        var log = new EditorLog();
        Assert.Null(log.Said);

        log.Add(LogKind.Editor, "Playing Demo");
        for (int i = 0; i < EditorLog.Capacity + 1; i++)
        {
            log.Add(LogKind.Game, $"line {i}");
        }

        Assert.DoesNotContain(log.Lines, line => line.Kind == LogKind.Editor);
        Assert.Equal(new LogLine(LogKind.Editor, "Playing Demo"), log.Said?.Untimed());

        log.Add(LogKind.Command, "crypt has no entity door/handel.", problem: true);
        log.Add(LogKind.Build, "Program.cs(14,9): error CS1002: ; expected", problem: true);
        Assert.Equal(new LogLine(LogKind.Command, "crypt has no entity door/handel.", Problem: true), log.Said?.Untimed());

        log.Clear();
        Assert.Null(log.Said);
    }

    [Fact]
    public void Numbers_a_line_the_same_after_older_ones_have_made_room()
    {
        var log = new EditorLog();
        for (int i = 0; i < EditorLog.Capacity * 2; i++)
        {
            log.Add(LogKind.Game, $"line {i}");
        }

        Assert.True(log.Gone > 0);
        Assert.Equal($"line {log.Gone}", log.Lines[0].Text);
        Assert.Equal(0, log.Cleared);

        log.Clear();
        log.Add(LogKind.Game, "after");

        Assert.Equal(EditorLog.Capacity * 2, log.Gone);
        Assert.Equal(log.Gone, log.Cleared);
        Assert.Equal("after", Assert.Single(log.Lines).Text);
    }

    [Fact]
    public void Counts_every_problem_there_has_been()
    {
        var log = new EditorLog();
        log.Add(LogKind.Build, "Program.cs(14,9): error CS1002: ; expected", problem: true);
        log.Add(LogKind.Build, "Restored.");
        Assert.Equal(1, log.Problems);

        log.Clear();
        log.Add(LogKind.Editor, "The build failed.", problem: true);
        Assert.Equal(2, log.Problems);
    }
}
