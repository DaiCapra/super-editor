using System.Numerics;
using Super.Ui;

namespace SuperEditor.Logging;

/// <summary>
/// The log's lines, oldest at the top, a whole line at a time. It stays at the newest as lines arrive, until someone
/// scrolls up to read.
/// </summary>
/// <remarks>
/// It isn't a <c>LazyVStack</c> in a <c>ScrollView</c>, as the hierarchy is, because a scroll view doesn't say how far it
/// has been scrolled. The list has to know that to follow the newest line only while someone is at the end, and to keep
/// the lines they read in place when the log drops its oldest. It keeps its own place and makes only the rows that show.
/// </remarks>
internal sealed record LogList(EditorLog Log) : UiView
{
    public const float RowHeight = 18f;

    /// <summary>How many lines show at once.</summary>
    public const int Rows = (int)((Height - 2f * Inset) / RowHeight);

    /// <summary>The room the panel leaves under its header and the line below that.</summary>
    public const float Height = EditorLayout.LogHeight - LogPanel.HeaderHeight - EditorLayout.Line;

    /// <summary>The least room over the first line and under the last.</summary>
    private const float Inset = 4f;

    protected override UiView Build()
    {
        var place = UseState(LogPlace.Newest);
        Use(() => Log.Revision);
        if (Log.Lines.Count == 0)
        {
            return new Text("The log is empty. What the game's build, the game and your commands say shows here.")
                .FontSize(12f)
                .Foreground(Tone.Muted)
                .LineLimit(1)
                .Padding(12f, 8f)
                .Id("log-empty");
        }

        var rows = new VStack(HorizontalAlignment.Leading, 0f);
        int first = place.Value.First(Log);
        int end = Math.Min(first + Rows, Log.Lines.Count);
        for (int i = first; i < end; i++)
        {
            rows.Add(new LogRow(Log.Lines[i]));
        }

        return new HStack(VerticalAlignment.Top, 0f)
        {
            // The wheel is taken by a view of the list's size behind the rows, which let the mouse through.
            rows.Padding(Inset, 0f, Inset, 0f)
                .Frame(height: Height, maxWidth: UiExtensions.Infinity, alignment: Alignment.TopLeading)
                .Background(new LogWheel(Log, place, new Spacer())),
            new LogWheel(Log, place, new LogBar(Log, place)).Frame(LogBar.Width, Height),
        };
    }
}

/// <summary>
/// Scrolls the log with the wheel over <paramref name="Content"/>. A <c>PanZoom</c> that neither pans nor zooms is what
/// Super has for being told of the wheel.
/// </summary>
internal sealed record LogWheel(EditorLog Log, State<LogPlace> Place, UiView Content) : UiView
{
    protected override UiView Build()
    {
        // As many lines as a list anywhere else in the editor would move, so the scroll speed setting counts here too.
        float lines = Environment.WheelStep / LogList.RowHeight;
        var still = UseState(new PanZoomState(1f, 1f)).Value;
        still.LimitPan(Vector2.Zero, Vector2.Zero);
        return new PanZoom(Content, still)
        {
            OnWheel = notches => Place.Value = Place.Value.Moved(Log, -notches * lines),
        };
    }
}

/// <summary>One line of the log: where it's from, quietly, and what it says, cut off where the panel ends.</summary>
internal sealed record LogRow(LogLine Line) : UiView
{
    private const float KindWidth = 58f;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        var ink = Line.Problem ? colors.Warning
            : Line.Own ? colors.Foreground.Mix(colors.MutedForeground, 0.25f)
            : colors.MutedForeground;
        return new HStack(VerticalAlignment.Center, 0f)
        {
            new Text(Line.Kind.ToString())
                .FontSize(11f)
                .Foreground(colors.MutedForeground with { A = 0.6f })
                .LineLimit(1)
                .Frame(width: KindWidth, alignment: Alignment.Leading),
            new Text(Line.OneLine).FontSize(12f).Foreground(ink).LineLimit(1),
        }
        .Padding(0f, 8f, 0f, 12f)
        .Frame(height: LogList.RowHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);
    }
}
