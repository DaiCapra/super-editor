namespace SuperEditor.Logging;

/// <summary>
/// Which of the log's lines show in a list with room for a few: the newest, whatever arrives, until someone scrolls up
/// to read. Then it's the same lines until they scroll back down to the end.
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
    public static bool Fits(EditorLog log) => log.Lines.Count <= LogList.Rows;

    /// <summary>The place in <see cref="EditorLog.Lines"/> of the top line that shows.</summary>
    public int First(EditorLog log) => (int)Math.Round(Top(log)) - log.Gone;

    /// <summary>How far down the log this is, from 0 at the oldest line to 1 at the newest.</summary>
    public float Along(EditorLog log) => Fits(log) ? 1f : (float)((Top(log) - log.Gone) / (End(log) - log.Gone));

    /// <summary>The place this many lines further down, or up for a negative number.</summary>
    public LogPlace Moved(EditorLog log, double lines) => At(log, Top(log) + lines);

    /// <summary>The place this far down the log, from 0 to 1 as <see cref="Along"/> has it.</summary>
    public static LogPlace To(EditorLog log, double along) => At(log, log.Gone + along * (End(log) - log.Gone));

    private static LogPlace At(EditorLog log, double top)
    {
        double inside = Math.Max(top, log.Gone);
        return inside >= End(log) - Near ? Newest : new LogPlace(inside);
    }

    /// <summary>
    /// The number of the top line. Lines that made room for newer ones leave the reader at the oldest there is, and ones
    /// that were cleared leave them at the newest.
    /// </summary>
    private double Top(EditorLog log)
    {
        int end = End(log);
        return Reading is { } top && top >= log.Cleared ? Math.Clamp(top, log.Gone, end) : end;
    }

    /// <summary>The number of the top line when the newest one is at the bottom.</summary>
    private static int End(EditorLog log) => log.Gone + Math.Max(log.Lines.Count - LogList.Rows, 0);
}
