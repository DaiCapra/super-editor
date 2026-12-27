using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor.Logging;

/// <summary>A place between two letters of the log. The line has the number that <see cref="EditorLog.Gone"/> gives it, so it stays the line's own.</summary>
internal readonly record struct LogSpot(int Line, int Index) : IComparable<LogSpot>
{
    public int CompareTo(LogSpot other) => (Line, Index).CompareTo((other.Line, other.Index));
}

/// <summary>
/// The text that's selected in the log, which the mouse is dragged over and Ctrl+C copies. It stays on the same lines as
/// new ones arrive, and loses the ones the log drops.
/// </summary>
/// <param name="copy">Puts a text on the clipboard.</param>
public sealed class LogSelection(EditorLog log, Action<string> copy)
{
    /// <summary>How many ticks pass between the lines a drag over an end of the list scrolls by, at 60 a second.</summary>
    private const int ScrollEvery = 3;

    private (LogSpot From, LogSpot To)? _ends;
    private bool? _pressed;
    private bool _dragging;
    private float _scale;

    /// <summary>How wide the letters are.</summary>
    internal LogLetters Letters { get; } = new();

    /// <summary>Where the lines are in the window, in interface units.</summary>
    internal UiRect Area { get; set; }

    /// <summary>Which of the lines show, which a drag past the first or the last of them changes.</summary>
    internal State<LogPlace>? Place { get; set; }

    /// <summary>Whether the mouse is over the lines, so Ctrl+A is for them.</summary>
    internal bool Hovered { get; set; }

    /// <summary>Rises whenever something else is selected, so a view knows to look again.</summary>
    public int Revision { get; private set; }

    /// <summary>What's selected, with each line on one of its own, or an empty text for nothing.</summary>
    public string Text
    {
        get
        {
            var parts = new List<string>();
            for (int i = 0; i < log.Lines.Count; i++)
            {
                if (In(i) is var (from, to))
                {
                    var line = log.Lines[i];
                    // A whole line is copied as it was said, also when that's on several lines.
                    parts.Add(from == 0 && to == line.OneLine.Length ? line.Text : line.OneLine[from..to]);
                }
            }

            return string.Join(Environment.NewLine, parts);
        }
    }

    /// <summary>Whether anything is selected.</summary>
    public bool Any => Sorted is not null;

    /// <summary>The part that's selected of the line at this place in <see cref="EditorLog.Lines"/>, or null for none of it.</summary>
    internal (int From, int To)? In(int place)
    {
        int line = place + log.Gone;
        if (Sorted is not var (first, last) || line < first.Line || line > last.Line)
        {
            return null;
        }

        int length = log.Lines[place].OneLine.Length;
        return (line == first.Line ? Math.Min(first.Index, length) : 0, line == last.Line ? Math.Min(last.Index, length) : length);
    }

    /// <summary>Whether the selection goes on after the line at this place.</summary>
    internal bool GoesOnAfter(int place) => Sorted is var (first, last) && first.Line <= place + log.Gone && place + log.Gone < last.Line;

    public void Copy()
    {
        if (Any)
        {
            copy(Text);
        }
    }

    public void SelectAll()
    {
        if (log.Lines.Count > 0)
        {
            Select((new LogSpot(log.Gone, 0), new LogSpot(log.Gone + log.Lines.Count - 1, log.Lines[^1].OneLine.Length)));
        }
    }

    /// <summary>
    /// The left button went down on the lines. Super says so as it happens, which is no time to change anything, so the
    /// next <see cref="Update"/> begins the selection there.
    /// </summary>
    /// <param name="extend">Whether what's selected is to end there and not begin.</param>
    internal void Press(bool extend) => _pressed = extend;

    /// <summary>The button is still down and the mouse has moved. Super doesn't tell when it's let go, so this is said for every frame.</summary>
    internal void Dragged() => _dragging = true;

    /// <summary>Follows the mouse, once a tick.</summary>
    /// <param name="scale">How many pixels an interface unit is.</param>
    public void Update(Input input, GameTime time, float scale)
    {
        if (scale != _scale)
        {
            _scale = scale;
            Letters.Forget();
            Revision++;
        }

        if (log.Lines.Count == 0)
        {
            _pressed = null;
            _dragging = false;
            return;
        }

        var mouse = input.Mouse.Position / scale;
        if (_pressed is { } extend)
        {
            _pressed = null;
            _dragging = false;
            var spot = SpotAt(mouse);
            Select((extend && _ends is { } ends ? ends.From : spot, spot));
        }
        else if (_dragging)
        {
            _dragging = false;
            if (time.IsEvery(ScrollEvery))
            {
                Scroll(mouse.Y);
            }

            if (_ends is { } ends)
            {
                Select((ends.From, SpotAt(mouse)));
            }
        }
    }

    /// <summary>The ends of what's selected with the first one first, without the lines that are gone. Null when that leaves nothing.</summary>
    private (LogSpot First, LogSpot Last)? Sorted
    {
        get
        {
            if (_ends is not var (from, to))
            {
                return null;
            }

            var (first, last) = from.CompareTo(to) <= 0 ? (from, to) : (to, from);
            var oldest = new LogSpot(log.Gone, 0);
            first = first.CompareTo(oldest) < 0 ? oldest : first;
            return first.CompareTo(last) < 0 && first.Line < log.Gone + log.Lines.Count ? (first, last) : null;
        }
    }

    private void Select((LogSpot From, LogSpot To) ends)
    {
        if (_ends != ends)
        {
            _ends = ends;
            Revision++;
        }
    }

    /// <summary>Goes a line up or down while the mouse is over or under the lines.</summary>
    private void Scroll(float y)
    {
        int by = y < Area.Y ? -1 : y >= Area.Bottom ? 1 : 0;
        if (by != 0 && Place is { } place)
        {
            place.Value = place.Value.Moved(log, by, LogList.RowsIn(Area.Height));
        }
    }

    /// <summary>The place in the text that's nearest to one in the window. Past the end of a row it's the end of its line, also of one that's cut off there.</summary>
    private LogSpot SpotAt(Vector2 at)
    {
        int rows = LogList.RowsIn(Area.Height);
        int row = Math.Clamp((int)MathF.Floor((at.Y - Area.Y - LogList.Inset) / LogList.RowHeight), 0, Math.Max(rows - 1, 0));
        int place = (Place?.Value ?? LogPlace.Newest).First(log, rows) + row;
        if (place >= log.Lines.Count)
        {
            return new LogSpot(log.Gone + log.Lines.Count - 1, log.Lines[^1].OneLine.Length);
        }

        string line = log.Lines[place].OneLine;
        float along = at.X - Area.X - LogRow.TextStart;
        int index = along >= Area.Width - LogRow.TextStart - LogRow.TextEnd ? line.Length : Letters.IndexAt(line, along);
        return new LogSpot(log.Gone + place, index);
    }
}
