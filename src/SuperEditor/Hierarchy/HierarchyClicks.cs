using Super;
using SuperEditor.Scenes;

namespace SuperEditor.Hierarchy;

/// <summary>
/// What a click on an entity's row does: it selects the entity, with Ctrl it adds it to the selected ones or takes it
/// out, and with Shift it selects every row from the last one clicked to this one. A second click soon after the first points the
/// scene view's camera at it.
/// </summary>
public sealed class HierarchyClicks(Input input, SceneSession session, HierarchyTree rows)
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

    public void Click(HierarchyRow row)
    {
        // What's taken out of a placed scene is gone, so the click is for what brought it here.
        var clicked = row.TakenOut && rows.Rows.FirstOrDefault(one => one.Path == WholeScene.OwnerOf(row.Path)) is { } owner ? owner : row;
        var last = _clicked;
        _clicked = null;
        if (input.Shift())
        {
            rows.SelectTo(clicked);
        }
        else if (input.Ctrl())
        {
            rows.Pick(clicked);
        }
        else
        {
            rows.Select(clicked);
            if (row.InGame)
            {
                return;
            }

            if (last is { } first && first.Row == row.Path && _tick - first.Tick <= _doubleClick)
            {
                session.Frame(row.Path);
            }
            else
            {
                _clicked = (row.Path, _tick);
            }
        }
    }
}
