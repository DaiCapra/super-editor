using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor;

/// <summary>
/// Tells whether a menu, a picker or anything else is open over the window's parts. Super doesn't say, but whatever is
/// open takes the mouse from the whole window: the mouse is over the interface then and over none of the parts. That can only be
/// seen while the mouse is in the window, so when it leaves, what was so last still counts.
/// </summary>
public sealed class PopupWatch
{
    /// <summary>
    /// How many ticks it has to look open, at 60 a second. The parts know of the mouse a frame after the interface does, so it
    /// looks that way for a moment each time the mouse goes from one to another.
    /// </summary>
    public const int SureTicks = 3;

    private readonly HashSet<string> _inside = [];
    private int _ticks;

    public bool Open { get; private set; }

    /// <summary>One part of the window, watched. It takes the mouse wherever nothing in it does.</summary>
    public UiView Part(string name, UiView part) => new Hoverable(inside =>
    {
        if (inside)
        {
            _inside.Add(name);
        }
        else
        {
            _inside.Remove(name);
        }

        return part;
    });

    /// <summary>
    /// Forgets the parts whose names start like this, but for these. One that goes away under the mouse never says that the mouse
    /// has left it.
    /// </summary>
    public void Keep(string start, IReadOnlySet<string> parts) => _inside.RemoveWhere(name => name.StartsWith(start, StringComparison.Ordinal) && !parts.Contains(name));

    public void Update(Input input, int sureTicks)
    {
        var mouse = input.Mouse;
        var (at, screen) = (mouse.Position, input.ScreenSize);
        if (!mouse.OverUi || mouse.Locked || Vector2.Clamp(at, Vector2.Zero, screen) != at)
        {
            _ticks = 0;
            return;
        }

        _ticks = _inside.Count == 0 ? _ticks + 1 : 0;
        Open = _ticks >= sureTicks || (Open && _inside.Count == 0);
    }
}
