using System.Numerics;
using Super.Ui;

namespace SuperEditor.Docking;

/// <summary>Where a panel goes when it's let go of.</summary>
/// <param name="Side">In the group as a tab, or at a side of it.</param>
/// <param name="Place">The group, or null for a side of the whole room.</param>
/// <param name="Bounds">The part of the window it gets.</param>
/// <param name="IsOver">Whether it gets a window of its own there, over the others.</param>
public sealed record DockSpot(DockSide Side, DockPlace? Place, UiRect Bounds, bool IsOver = false);

/// <summary>A small square that shows while a panel is dragged. Letting go on it puts the panel in its spot.</summary>
public sealed record DockGuide(DockSpot Spot, UiRect Bounds);

/// <summary>Works out where a panel that's dragged can go.</summary>
public static class DockSpots
{
    /// <summary>How big a guide is, and the room between two.</summary>
    public const float GuideSize = 34f;
    private const float Gap = 4f;

    /// <summary>How far the guides for the sides of the whole room are from them.</summary>
    private const float Margin = 10f;

    /// <summary>Where the mouse holds a panel that floats, from its corner.</summary>
    private static readonly Vector2 Hold = new(48f, DockPlace.HeaderHeight / 2f);

    /// <summary>The guides there are with the mouse here: one at each side of the room, and round the middle of the group under the mouse.</summary>
    public static IReadOnlyList<DockGuide> Guides(DockPlaces places, EditorPanel panel, Vector2 mouse)
    {
        var room = places.Room;
        var middle = MiddleOf(room);
        var guides = new List<DockGuide>
        {
            Beside(DockSide.Left, null, new Vector2(room.X + Margin + GuideSize / 2f, middle.Y)),
            Beside(DockSide.Right, null, new Vector2(room.Right - Margin - GuideSize / 2f, middle.Y)),
            Beside(DockSide.Top, null, new Vector2(middle.X, room.Y + Margin + GuideSize / 2f)),
            Beside(DockSide.Bottom, null, new Vector2(middle.X, room.Bottom - Margin - GuideSize / 2f)),
        };

        if (Under(places, mouse) is { } place && !IsAlone(place, panel))
        {
            var centre = MiddleOf(place.Bounds);
            const float step = GuideSize + Gap;
            if (Takes(place, panel))
            {
                guides.Add(new DockGuide(new DockSpot(DockSide.Tabs, place, place.Bounds), Square(centre)));
            }

            if (place.Floating is null)
            {
                guides.Add(Beside(DockSide.Left, place, centre - new Vector2(step, 0f)));
                guides.Add(Beside(DockSide.Right, place, centre + new Vector2(step, 0f)));
                guides.Add(Beside(DockSide.Top, place, centre - new Vector2(0f, step)));
                guides.Add(Beside(DockSide.Bottom, place, centre + new Vector2(0f, step)));
            }
        }

        return guides;

        DockGuide Beside(DockSide side, DockPlace? beside, Vector2 at) => new(new DockSpot(side, beside, SideOf(beside?.Bounds ?? room, side)), Square(at));
    }

    /// <summary>
    /// Where a panel goes that's let go of here: to the guide under the mouse, in the group whose tabs are, or else in a
    /// window of its own. It's null where it would stay as it is.
    /// </summary>
    /// <param name="size">The size it has when it floats.</param>
    public static DockSpot? At(DockPlaces places, EditorPanel panel, Vector2 mouse, UiSize size)
    {
        // The guides of a group lie over the ones of the room where the two meet.
        if (Guides(places, panel, mouse).LastOrDefault(guide => guide.Bounds.Contains(mouse.X, mouse.Y)) is { } guide)
        {
            return guide.Spot;
        }

        if (Under(places, mouse) is { } place && place.Header.Contains(mouse.X, mouse.Y))
        {
            return !place.Tabs.Contains(panel) && Takes(place, panel) ? new DockSpot(DockSide.Tabs, place, place.Bounds) : null;
        }

        if (!DockLayout.CanFloat(panel))
        {
            return null;
        }

        var room = places.Room;
        return new DockSpot(
            DockSide.Tabs,
            null,
            new UiRect(
                Math.Clamp(mouse.X - Hold.X, room.X, MathF.Max(room.Right - size.Width, room.X)),
                Math.Clamp(mouse.Y - Hold.Y, room.Y, MathF.Max(room.Bottom - size.Height, room.Y)),
                size.Width,
                size.Height),
            IsOver: true);
    }

    /// <summary>How big a panel is that comes to float, which is no bigger than the room.</summary>
    public static UiSize FloatSize(EditorPanel panel, UiRect room)
    {
        var (width, height) = panel switch
        {
            EditorPanel.Game or EditorPanel.Records or EditorPanel.Files => (680f, 440f),
            EditorPanel.Log or EditorPanel.Problems => (680f, 280f),
            _ => (EditorLayout.PropertiesWidth + 20f, 440f),
        };
        return new UiSize(MathF.Min(width, room.Width), MathF.Min(height, room.Height));
    }

    /// <summary>The group under the mouse, the one on top when there are several.</summary>
    private static DockPlace? Under(DockPlaces places, Vector2 mouse) => places.Places.LastOrDefault(place => place.Bounds.Contains(mouse.X, mouse.Y));

    /// <summary>Whether the panel is all that shows in the group, which has no place beside itself.</summary>
    private static bool IsAlone(DockPlace place, EditorPanel panel) => place.Tabs is [var only] && only == panel;

    private static bool Takes(DockPlace place, EditorPanel panel) => place.Floating is null || DockLayout.CanFloat(panel);

    private static Vector2 MiddleOf(UiRect area) => new(area.X + area.Width / 2f, area.Y + area.Height / 2f);

    private static UiRect Square(Vector2 middle) => new(middle.X - GuideSize / 2f, middle.Y - GuideSize / 2f, GuideSize, GuideSize);

    /// <summary>The part of an area that a panel gets at a side of it.</summary>
    private static UiRect SideOf(UiRect area, DockSide side)
    {
        float width = MathF.Min(DockLayout.NewWidth, area.Width / 2f);
        float height = MathF.Min(DockLayout.NewHeight, area.Height / 2f);
        return side switch
        {
            DockSide.Left => area with { Width = width },
            DockSide.Right => area with { X = area.Right - width, Width = width },
            DockSide.Top => area with { Height = height },
            _ => area with { Y = area.Bottom - height, Height = height },
        };
    }
}
