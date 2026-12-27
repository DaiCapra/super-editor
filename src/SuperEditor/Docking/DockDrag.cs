using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor.Docking;

/// <summary>What the mouse has hold of among the panels.</summary>
public abstract record DockHold;

/// <summary>A panel by its tab, on its way to another place.</summary>
public sealed record PanelHold(EditorPanel Panel) : DockHold;

/// <summary>The line between two pieces.</summary>
public sealed record DividerHold(DockNode Before, DockNode After, bool Down) : DockHold;

/// <summary>A window that floats, by these of its edges, or by its header for none, which moves it.</summary>
public sealed record FloatHold(DockFloat Floating, WindowEdges Edges) : DockHold;

/// <summary>
/// Follows a drag of a panel, of the line between two or of a window that floats. The interface tells where a drag starts
/// and where it ends, and in between it's followed here, once a tick.
/// </summary>
/// <param name="scale">How many of the mouse's pixels an interface unit is.</param>
public sealed class DockDrag(EditorPanels panels, Input input, Func<float> scale)
{
    /// <summary>
    /// How many ticks a drag goes on without the interface showing it. More than one goes by between two frames of a slow
    /// computer.
    /// </summary>
    private const int Unseen = 30;

    private DockHold? _held;
    private bool _moved;
    private int _unseen;

    /// <summary>Where the mouse was when it took hold, and where the line or the window was that it has hold of.</summary>
    private (Vector2 Mouse, UiRect Bounds)? _from;

    /// <summary>What's being dragged, or null while nothing is. A press that hasn't moved yet may still be a click.</summary>
    public DockHold? Held { get; private set; }

    /// <summary>The panel that's being dragged, or null.</summary>
    public EditorPanel? Panel => (Held as PanelHold)?.Panel;

    /// <summary>Where the panel that's dragged goes when it's let go of now, or null when it stays.</summary>
    public DockSpot? Spot { get; private set; }

    /// <summary>The guides there are now for the panel that's dragged.</summary>
    public IReadOnlyList<DockGuide> Guides { get; private set; } = [];

    /// <summary>Takes hold of something, as the mouse went down on it.</summary>
    public DockHold Grab(DockHold hold)
    {
        End();
        _held = hold;
        return hold;
    }

    /// <summary>
    /// Says that the mouse has gone far enough for a drag and is still down. The interface only tells that by showing what's
    /// dragged, so this is said for every frame.
    /// </summary>
    internal void Move()
    {
        _moved = _held is not null;
        _unseen = 0;
    }

    /// <summary>Lets go of what's held where the mouse is now.</summary>
    public void Drop()
    {
        if (_held is null)
        {
            return;
        }

        Held = _held;
        Follow();
        if (Panel is not { } panel)
        {
            panels.Keep();
        }
        else if (Spot is { } spot)
        {
            panels.Drop(panel, spot);
        }

        End();
    }

    /// <summary>Follows the mouse, once a tick. Escape puts back what there was.</summary>
    public void Update()
    {
        if (_held is null)
        {
            return;
        }

        _from ??= (Mouse, BoundsOf(_held));
        if (_moved)
        {
            Held = _held;
        }

        if (Held is null)
        {
            return;
        }

        if (input.Pressed(Key.Escape))
        {
            GiveUp();
        }
        else if (!input.Mouse.OverUi || ++_unseen > Unseen)
        {
            // It was let go of outside the window or before anything could take it, which the interface doesn't tell. A panel
            // stays where it was then.
            if (Panel is null)
            {
                panels.Keep();
            }

            End();
        }
        else
        {
            Follow();
        }
    }

    /// <summary>Puts back what there was before the drag.</summary>
    public void GiveUp()
    {
        if (Held is FloatHold { Floating: var floating } && _from is { } from)
        {
            panels.Place(floating, from.Bounds);
        }
        else if (Held is DividerHold divider && _from is { } at)
        {
            panels.Divide(divider.Before, divider.After, divider.Down ? at.Bounds.Y : at.Bounds.X);
        }

        End();
    }

    private Vector2 Mouse => input.Mouse.Position / scale();

    private void Follow()
    {
        var mouse = Mouse;
        switch (Held)
        {
            case PanelHold { Panel: var panel }:
                Guides = DockSpots.Guides(panels.Places, panel, mouse);
                Spot = DockSpots.At(panels.Places, panel, mouse, SizeOf(panel));
                break;
            case DividerHold divider when _from is { } start:
                var line = mouse - start.Mouse + new Vector2(start.Bounds.X, start.Bounds.Y);
                panels.Divide(divider.Before, divider.After, divider.Down ? line.Y : line.X);
                break;
            case FloatHold { Floating: var floating, Edges: var edges } when _from is { } from:
                panels.Place(floating, Moved(from.Bounds, edges, mouse - from.Mouse));
                break;
        }
    }

    /// <summary>A window after some of its edges, or all of it for none, have followed the mouse this far.</summary>
    private UiRect Moved(UiRect bounds, WindowEdges edges, Vector2 by)
    {
        if (edges == WindowEdges.None)
        {
            return bounds with { X = bounds.X + by.X, Y = bounds.Y + by.Y };
        }

        var room = panels.Room;
        return bounds with
        {
            Width = edges.HasFlag(WindowEdges.Right) ? Math.Min(bounds.Width + by.X, room.Right - bounds.X) : bounds.Width,
            Height = edges.HasFlag(WindowEdges.Bottom) ? Math.Min(bounds.Height + by.Y, room.Bottom - bounds.Y) : bounds.Height,
        };
    }

    /// <summary>One that has a window for itself keeps its size.</summary>
    private UiSize SizeOf(EditorPanel panel) => panels.PlaceOf(panel) is { Floating: not null, Tabs.Count: 1 } place
        ? place.Bounds.Size
        : DockSpots.FloatSize(panel, panels.Room);

    private UiRect BoundsOf(DockHold hold) => hold switch
    {
        FloatHold { Floating: var floating } => panels.Places.Places.FirstOrDefault(place => place.Floating == floating)?.Bounds ?? default,
        DividerHold divider => panels.Places.Dividers.FirstOrDefault(line => line.Before == divider.Before && line.After == divider.After)?.Bounds ?? default,
        _ => default,
    };

    private void End()
    {
        (_held, Held, _moved, _unseen, _from, Spot, Guides) = (null, null, false, 0, null, null, []);
    }
}
