using Super;

namespace SuperEditor.Hierarchy;

/// <summary>
/// What a click on an entity's row does: it selects the entity, with Ctrl it adds it to the selected ones or takes it
/// out, and with Shift it selects every row from the last one clicked to this one. A second click soon after the first points the
/// scene view's camera at it.
/// </summary>
public sealed class HierarchyClicks(Input input, SceneSession session)
{
    /// <summary>How long after a click another one makes it a double click, in ticks at 60 a second.</summary>
    private const int DoubleClick = 24;

    private (string Row, long Tick)? _clicked;
    private long _tick;
    private int _doubleClick = DoubleClick;

    /// <summary>Keeps the time, for telling two clicks from a double one.</summary>
    public void Follow(GameTime time)
    {
        _tick = time.Tick;
        _doubleClick = time.Scaled(DoubleClick);
    }

    /// <param name="path">The entity the click selects.</param>
    /// <param name="inside">The row that was clicked, when that's of something inside the placed scene the entity brought.</param>
    public void Click(string path, string? inside = null)
    {
        string row = inside ?? path;
        var last = _clicked;
        _clicked = null;
        if (input.Shift())
        {
            session.SelectTo(path);
        }
        else if (input.Ctrl())
        {
            session.Pick(path);
        }
        else
        {
            session.Select(path);
            if (last is { } first && first.Row == row && _tick - first.Tick <= _doubleClick)
            {
                session.Frame(row);
            }
            else
            {
                _clicked = (row, _tick);
            }
        }
    }
}
