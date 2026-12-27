namespace SuperEditor.Logging;

/// <summary>
/// Which of the log's lines show in a list with room for a few: the newest, whatever arrives, until someone scrolls up
/// to read. Then it's the same lines until they scroll back down to the end. How many rows the list has room for is given
/// each time, as that can change.
/// </summary>
/// <param name="Reading">
/// The number of the top line while someone reads further up, as <see cref="EditorLog.Gone"/> counts them, or null while
/// the newest line shows. The part after the point is a turn of the wheel too small to move a whole line yet.
/// </param>
internal readonly record struct LogPlace(double? Reading)
{
    /// <summary>Close enough to the end to be there, as sums of fractions seldom come out whole.</summary>
    private const double Near = 0.01;

    /// <summary>At the newest line.</summary>
    public static LogPlace Newest => default;

    /// <summary>Whether everything in the log fits, so there's nowhere to scroll to.</summary>
    public static bool Fits(EditorLog log, int rows) => log.Lines.Count <= rows;

    /// <summary>The place in <see cref="EditorLog.Lines"/> of the top line that shows.</summary>
    public int First(EditorLog log, int rows) => (int)Math.Round(Top(log, rows)) - log.Gone;

    /// <summary>How far down the log this is, from 0 at the oldest line to 1 at the newest.</summary>
    public float Along(EditorLog log, int rows) => Fits(log, rows) ? 1f : (float)((Top(log, rows) - log.Gone) / (End(log, rows) - log.Gone));

    /// <summary>The place this many lines further down, or up for a negative number.</summary>
    public LogPlace Moved(EditorLog log, double lines, int rows) => At(log, Top(log, rows) + lines, rows);

    /// <summary>The place this far down the log, from 0 to 1 as <see cref="Along"/> has it.</summary>
    public static LogPlace To(EditorLog log, double along, int rows) => At(log, log.Gone + along * (End(log, rows) - log.Gone), rows);

    private static LogPlace At(EditorLog log, double top, int rows)
    {
        double inside = Math.Max(top, log.Gone);
        return inside >= End(log, rows) - Near ? Newest : new LogPlace(inside);
    }

    /// <summary>
    /// The number of the top line. Lines that made room for newer ones leave the reader at the oldest there is, and ones
    /// that were cleared leave them at the newest.
    /// </summary>
    private double Top(EditorLog log, int rows)
    {
        int end = End(log, rows);
        return Reading is { } top && top >= log.Cleared ? Math.Clamp(top, log.Gone, end) : end;
    }

    /// <summary>The number of the top line when the newest one is at the bottom.</summary>
    private static int End(EditorLog log, int rows) => log.Gone + Math.Max(log.Lines.Count - rows, 0);
}
