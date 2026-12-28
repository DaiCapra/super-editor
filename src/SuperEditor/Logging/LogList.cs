using System.Globalization;
using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Fonts;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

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
/// <param name="Height">How tall the list is, which says how many lines show at once.</param>
internal sealed record LogList(EditorLog Log, LogSelection Selection, float Height, EditorSettings Settings) : UiView
{
    public const float RowHeight = 18f;

    /// <summary>The least room over the first line and under the last.</summary>
    public const float Inset = 4f;

    /// <summary>How many lines show at once in a list this tall.</summary>
    public static int RowsIn(float height) => Math.Max((int)((height - 2f * Inset) / RowHeight), 1);

    protected override UiView Build()
    {
        var place = UseState(LogPlace.Newest);
        Use(() => Log.Revision);
        Use(() => Selection.Revision);
        Use(() => (Shortcuts.Copy.In(Settings), Shortcuts.SelectAll.In(Settings)));
        Selection.Place = place;
        if (Log.Lines.Count == 0)
        {
            Selection.Hovered = false;
            return new Spacer();
        }

        int rows = RowsIn(Height);
        int first = place.Value.First(Log, rows);
        var lines = Log.Lines.Skip(first).Take(rows).ToList();

        // The wheel is taken by a view of the list's size behind the rows, which let the mouse through.
        var text = new VStack(HorizontalAlignment.Leading, 0f) { lines.Select((line, row) => Row(line, first + row)) }
            .Padding(0f, Inset)
            .Frame(height: Height, maxWidth: UiExtensions.Infinity, alignment: Alignment.TopLeading)
            .Background(new LogWheel(Log, place, rows, new Spacer()));
        return new HStack(VerticalAlignment.Top, 0f)
        {
            Selectable(LogText.Of(Selection, text, lines.Select(line => line.OneLine))),
            new LogWheel(Log, place, rows, new LogBar(Log, place, Height)).Frame(LogBar.Width, Height),
        };
    }

    private LogRow Row(LogLine line, int place) => new(line, Selection.In(place), Selection.GoesOnAfter(place), Selection.Letters);

    /// <summary>
    /// Lets the mouse select in the rows. It's a drag that carries nothing anywhere. What it would show at the mouse is drawn in
    /// every frame of it, which is how the selection knows that the button is still down.
    /// </summary>
    private UiView Selectable(UiView rows) => new Hoverable(inside =>
    {
        Selection.Hovered = inside;
        return rows;
    })
    .Draggable(
        start =>
        {
            if (start.Button != MouseButton.Left)
            {
                return null;
            }

            Selection.Press(start.Shift);
            return Selection;
        },
        selection => new Canvas(_ => selection.Dragged()) { Redraws = true })
    .ContextMenu(
    [
        new MenuItem("Copy", Selection.Copy) { Shortcut = Shortcuts.Copy.Shown(Settings), Disabled = !Selection.Any },
        new MenuItem("Select all", Selection.SelectAll) { Shortcut = Shortcuts.SelectAll.Shown(Settings) },
    ]);
}

/// <summary>
/// Scrolls the log with the wheel over <paramref name="Content"/>. A <c>PanZoom</c> that neither pans nor zooms is what
/// Super has for being told of the wheel.
/// </summary>
internal sealed record LogWheel(EditorLog Log, State<LogPlace> Place, int Rows, UiView Content) : UiView
{
    protected override UiView Build()
    {
        // As many lines as a list anywhere else in the editor would move, so the scroll speed setting counts here too.
        float lines = Environment.WheelStep / LogList.RowHeight;
        var still = UseState(new PanZoomState(1f, 1f)).Value;
        still.LimitPan(Vector2.Zero, Vector2.Zero);
        return new PanZoom(Content, still)
        {
            OnWheel = notches => Place.Value = Place.Value.Moved(Log, -notches * lines, Rows),
        };
    }
}

/// <summary>One line of the log: when it came and where it's from, quietly, and what it says, cut off where the panel ends.</summary>
/// <param name="Selected">The part of the text that's selected, or null for none of it.</param>
/// <param name="GoesOn">Whether the selection goes on in the next line, which shows as a bit more of it after the text.</param>
internal sealed record LogRow(LogLine Line, (int From, int To)? Selected, bool GoesOn, LogLetters Letters) : UiView
{
    /// <summary>How far into the row the text begins, and how far from the row's end it stops.</summary>
    public const float TextStart = Before + TimeWidth + KindWidth;
    public const float TextEnd = 8f;

    public const float TextSize = 12f;

    private const float Before = 12f;
    private const float TimeWidth = 66f;
    private const float KindWidth = 58f;

    /// <summary>How much more is marked where the selection goes on in the next line.</summary>
    private const float LineEnd = 4f;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        var ink = Line.Problem ? colors.Warning
            : Line.Own ? colors.Foreground.Mix(colors.MutedForeground, 0.25f)
            : colors.MutedForeground;
        return new HStack(VerticalAlignment.Center, 0f)
        {
            Quiet(Line.At.ToString("HH:mm:ss", CultureInfo.InvariantCulture), TimeWidth, colors),
            Quiet(Line.Kind.ToString(), KindWidth, colors),
            new Text(Line.OneLine).Font(EditorFonts.Mono).FontSize(TextSize).Foreground(ink).LineLimit(1),
        }
        .Padding(0f, TextEnd, 0f, Before)
        .Frame(height: LogList.RowHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
        .Background(Selected is var (from, to) ? new Canvas(draw => Mark(draw, from, to)) : new Spacer());
    }

    /// <summary>What's before the text, in a column this wide.</summary>
    private static UiView Quiet(string text, float width, ThemeColors colors) => new Text(text)
        .Font(EditorFonts.Mono)
        .FontSize(11f)
        .Foreground(colors.MutedForeground with { A = 0.6f })
        .LineLimit(1)
        .Frame(width: width, alignment: Alignment.Leading);

    /// <summary>Marks the selected part, behind the text. It's worked out as it's drawn, when the letters have been measured.</summary>
    private void Mark(CanvasDrawing draw, int from, int to)
    {
        float end = draw.Size.Width - TextEnd;
        float left = Math.Min(TextStart + Letters.PlaceOf(Line.OneLine, from), end);
        float right = Math.Min(TextStart + Letters.PlaceOf(Line.OneLine, to) + (GoesOn ? LineEnd : 0f), end);
        draw.Rectangle(new UiRect(left, 0f, right - left, draw.Size.Height), EditorLook.Accent);
    }
}
