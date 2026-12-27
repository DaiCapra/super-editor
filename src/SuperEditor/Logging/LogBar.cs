using Super.Ui;

namespace SuperEditor.Logging;

/// <summary>
/// The bar beside the log's lines, which looks like a scroll view's: the thumb says which part of the log shows, and a
/// click on the bar goes there. It shows nothing while every line fits.
/// </summary>
internal sealed record LogBar(EditorLog Log, State<LogPlace> Place, float Height) : UiView
{
    /// <summary>The room the bar takes, which is a scroll view's.</summary>
    public const float Width = 10f;

    /// <summary>
    /// How tall each strip of the bar is. Super says that a view was clicked and not where, so the bar is made of
    /// strips that each go to their own place.
    /// </summary>
    private const float StripHeight = 3f;

    protected override UiView Build()
    {
        if (Use(() => LogPlace.Fits(Log, LogList.RowsIn(Height))))
        {
            return new Spacer().Frame(Width, Height);
        }

        var strips = new VStack(HorizontalAlignment.Leading, 0f) { Enumerable.Range(0, (int)(Height / StripHeight)).Select(Strip) };
        return new Hoverable(inside => strips
            .Frame(Width, Height, alignment: Alignment.TopLeading)
            .Overlay(new LogThumb(Log, Place, Height, inside).IgnoresPointer(), Alignment.TopLeading));
    }

    /// <summary>One strip of the bar, counted from the top.</summary>
    private UiView Strip(int strip) =>
        EditorLook.Clickable(_ => new Spacer().Frame(Width, StripHeight), () => Go(strip)).Id($"log-bar:{strip}");

    /// <summary>Goes to where the thumb's middle is on this strip, as far as the ends let it.</summary>
    private void Go(int strip)
    {
        float thumb = LogThumb.LengthFor(Log, Height);
        float along = ((strip + 0.5f) * StripHeight - thumb / 2f) / (Height - thumb);
        Place.Value = LogPlace.To(Log, Math.Clamp(along, 0f, 1f), LogList.RowsIn(Height));
    }
}

/// <summary>The part of the bar that says which lines show. It widens and brightens while the mouse is over the bar.</summary>
internal sealed record LogThumb(EditorLog Log, State<LogPlace> Place, float Height, bool Lit) : UiView
{
    private const float Shortest = 28f;

    /// <summary>How long the thumb is: as much of the bar as the lines that show are of the log, and never too short to see.</summary>
    public static float LengthFor(EditorLog log, float height) =>
        Math.Clamp(height * LogList.RowsIn(height) / Math.Max(log.Lines.Count, 1), Math.Min(Shortest, height), height);

    protected override UiView Build()
    {
        Use(() => Log.Revision);
        var look = Environment.Theme.Scrollbar;
        float length = LengthFor(Log, Height);
        float top = Place.Value.Along(Log, LogList.RowsIn(Height)) * (Height - length);
        return new Capsule()
            .Fill(Lit ? look.ThumbHover : look.Thumb)
            .Frame(LogBar.Width - 2f * (Lit ? look.ThumbHoverInset : look.ThumbInset), length)
            .Frame(width: LogBar.Width)
            .Offset(y: top)
            .Id("log-thumb");
    }
}
