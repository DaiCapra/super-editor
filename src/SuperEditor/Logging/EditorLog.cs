namespace SuperEditor.Logging;

/// <summary>Where a line of the log comes from.</summary>
public enum LogKind
{
    /// <summary>The editor saying what it's doing, such as that it's building the game.</summary>
    Editor,

    /// <summary>A command that was run, or its answer.</summary>
    Command,

    /// <summary>A line the game's build printed.</summary>
    Build,

    /// <summary>A line the running game printed.</summary>
    Game,
}

/// <summary>One line of the log.</summary>
/// <param name="Problem">Whether the line says something went wrong.</param>
public readonly record struct LogLine(LogKind Kind, string Text, bool Problem = false)
{
    /// <summary>When it was added to the log, on the computer's clock.</summary>
    public DateTime At { get; init; }

    /// <summary>Whether it's the editor's own or a command's, and not something the build or the game printed.</summary>
    public bool Own => Kind is LogKind.Editor or LogKind.Command;

    /// <summary>The text with nothing in it that would start a new line, for where there's room for one.</summary>
    public string OneLine => Text.ReplaceLineEndings(" ");
}

/// <summary>
/// What the editor, its commands, the game's build and the running game have said, oldest first. It's the one place all
/// of them write to, and the log panel shows it. Only the newest lines are kept.
/// </summary>
/// <param name="clock">Says when each line was added, or null for the computer's own clock.</param>
public sealed class EditorLog(TimeProvider? clock = null)
{
    /// <summary>How many lines are kept. A game can print without end.</summary>
    public const int Capacity = 5000;

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly List<LogLine> _lines = [];

    /// <summary>The lines, oldest first.</summary>
    public IReadOnlyList<LogLine> Lines => _lines;

    /// <summary>Rises whenever the lines change, so a view knows to look again.</summary>
    public int Revision { get; private set; }

    /// <summary>
    /// How many lines came before the first of <see cref="Lines"/> and are gone. Added to a line's place in the list it
    /// gives a number that stays the line's own when older ones make room.
    /// </summary>
    public int Gone { get; private set; }

    /// <summary>What <see cref="Gone"/> was when the log was last emptied. A line with a lower number was cleared.</summary>
    public int Cleared { get; private set; }

    /// <summary>
    /// How many lines have said that something went wrong, with the ones that are gone. It never falls, so whoever
    /// remembers it can tell that another has come.
    /// </summary>
    public int Problems { get; private set; }

    /// <summary>
    /// The newest line that's the editor's own or a command's, and not something the build or the game printed. Null when
    /// there has been none since the log was last emptied.
    /// </summary>
    public LogLine? Said { get; private set; }

    public void Add(LogKind kind, string text, bool problem = false)
    {
        if (_lines.Count >= Capacity)
        {
            _lines.RemoveRange(0, Capacity / 10);
            Gone += Capacity / 10;
        }

        var line = new LogLine(kind, text, problem) { At = _clock.GetLocalNow().DateTime };
        _lines.Add(line);
        if (line.Own)
        {
            Said = line;
        }

        if (problem)
        {
            Problems++;
        }

        Revision++;
    }

    /// <summary>
    /// Adds a text of several lines with each on a line of its own, such as a command's answer that prints a scene. The
    /// first counts as what was said, as it says what the rest is.
    /// </summary>
    public void AddLines(LogKind kind, string text, bool problem = false)
    {
        string[] lines = text.ReplaceLineEndings("\n").Split('\n');
        Add(kind, lines[0], problem);
        var said = Said;
        foreach (string line in lines.Skip(1))
        {
            Add(kind, line, problem);
        }

        Said = said;
    }

    /// <summary>Takes the newest lines out again, for others to come in their place. None of them may say that something went wrong.</summary>
    public void TakeBack(int count)
    {
        _lines.RemoveRange(_lines.Count - count, count);
        Said = _lines.FindLast(line => line.Own) is { Text: not null } said ? said : null;
        Revision++;
    }

    public void Clear()
    {
        Gone += _lines.Count;
        Cleared = Gone;
        Said = null;
        _lines.Clear();
        Revision++;
    }
}
