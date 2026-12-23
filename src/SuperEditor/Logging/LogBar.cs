using Super.Ui;

namespace SuperEditor.Logging;

/// <summary>
/// The bar beside the log's lines, which looks like a scroll view's: the thumb says which part of the log shows, and a
/// click on the bar goes there. It shows nothing while every line fits.
/// </summary>
internal sealed record LogBar(EditorLog Log, State<LogPlace> Place) : UiView
{
    /// <summary>The room the bar takes, which is a scroll view's.</summary>
    public const float Width = 10f;

    /// <summary>
    /// How tall each strip of the bar is. Super says that a view was clicked and not where, so the bar is made of
    /// strips that each go to their own place.
    /// </summary>
    private const float StripHeight = 3f;

    /// <summary>How many strips the bar has, from the top.</summary>
    public const int Strips = (int)(LogList.Height / StripHeight);

    /// <summary>The id of a strip of the bar.</summary>
    public static string StripId(int strip) => $"log-bar:{strip}";

    protected override UiView Build()
    {
        if (Use(() => LogPlace.Fits(Log)))
        {
            return new Spacer().Frame(Width, LogList.Height);
        }

        var strips = new VStack(HorizontalAlignment.Leading, 0f);
        for (int i = 0; i < Strips; i++)
        {
            int strip = i;
            strips.Add(new Pressable(_ => new Spacer().Frame(Width, StripHeight), () => Go(strip)) { Focusable = false }.Id(StripId(strip)));
        }

        return new Hoverable(inside => strips
            .Frame(Width, LogList.Height, alignment: Alignment.TopLeading)
            .Overlay(new LogThumb(Log, Place, inside).IgnoresPointer(), Alignment.TopLeading));
    }

    /// <summary>Goes to where the thumb's middle is on this strip, as far as the ends let it.</summary>
    private void Go(int strip)
    {
        float thumb = LogThumb.LengthFor(Log);
        float along = ((strip + 0.5f) * StripHeight - thumb / 2f) / (LogList.Height - thumb);
        Place.Value = LogPlace.To(Log, Math.Clamp(along, 0f, 1f));
    }
}

/// <summary>The part of the bar that says which lines show. It widens and brightens while the mouse is over the bar.</summary>
internal sealed record LogThumb(EditorLog Log, State<LogPlace> Place, bool Lit) : UiView
{
    private const float Shortest = 28f;

    /// <summary>How long the thumb is: as much of the bar as the lines that show are of the log, and never too short to see.</summary>
    public static float LengthFor(EditorLog log) =>
        Math.Clamp(LogList.Height * LogList.Rows / Math.Max(log.Lines.Count, 1), Shortest, LogList.Height);

    protected override UiView Build()
    {
        Use(() => Log.Revision);
        var look = Environment.Theme.Scrollbar;
        float length = LengthFor(Log);
        float top = Place.Value.Along(Log) * (LogList.Height - length);
        return new Capsule()
            .Fill(Lit ? look.ThumbHover : look.Thumb)
            .Frame(LogBar.Width - 2f * (Lit ? look.ThumbHoverInset : look.ThumbInset), length)
            .Frame(width: LogBar.Width)
            .Offset(y: top)
            .Id("log-thumb");
    }
}
