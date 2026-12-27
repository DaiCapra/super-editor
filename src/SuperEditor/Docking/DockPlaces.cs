using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Docking;

/// <summary>A group of panels as it shows now.</summary>
/// <param name="Tabs">Its panels that aren't put away.</param>
/// <param name="Front">The one that shows.</param>
/// <param name="Bounds">Where it is, in interface units from the window's corner.</param>
/// <param name="Floating">The window it floats in, or null when it's docked.</param>
public sealed record DockPlace(DockNode Group, IReadOnlyList<EditorPanel> Tabs, EditorPanel Front, UiRect Bounds, DockFloat? Floating)
{
    public const float HeaderHeight = HierarchyPanel.HeaderHeight;

    /// <summary>How thick the line round one that floats is.</summary>
    private float Edge => Floating is null ? 0f : EditorLayout.Line;

    /// <summary>Where the tabs are.</summary>
    public UiRect Header => new(Bounds.X + Edge, Bounds.Y + Edge, MathF.Max(Bounds.Width - 2f * Edge, 0f), HeaderHeight);

    /// <summary>Where the panel itself is, under the tabs and the line below them.</summary>
    public UiRect Inside
    {
        get
        {
            float top = Header.Bottom + EditorLayout.Line;
            return new UiRect(Header.X, top, Header.Width, MathF.Max(Bounds.Bottom - Edge - top, 0f));
        }
    }
}

/// <summary>The line between two pieces beside or under each other, which a drag moves.</summary>
/// <param name="Before">The piece on the left of it or over it.</param>
/// <param name="After">The other one.</param>
/// <param name="Start">Where the first of the two starts along the row or the column, and the other ends.</param>
public sealed record DockDivider(DockNode Holder, DockNode Before, DockNode After, UiRect Bounds, float Start, float End);

/// <summary>Where everything in the window is for one layout and one size of the room.</summary>
/// <param name="Room">The room the panels have, between the title bar and the status bar.</param>
/// <param name="Places">The groups, the ones that float after the docked ones and the one on top last.</param>
public sealed record DockPlaces(UiRect Room, IReadOnlyList<DockPlace> Places, IReadOnlyList<DockDivider> Dividers)
{
    /// <summary>The least a piece gets while there's room.</summary>
    public const float SmallestPart = 120f;

    /// <summary>The smallest a window that floats gets.</summary>
    public const float SmallestFloat = 180f;

    /// <summary>The panels that want the room that's left over, the first the most.</summary>
    private static readonly EditorPanel[] Stretching = [EditorPanel.Scene, EditorPanel.Game, EditorPanel.Records, EditorPanel.Files];

    /// <param name="isOpen">Whether a panel isn't put away.</param>
    public static DockPlaces Of(DockLayout layout, UiRect room, Predicate<EditorPanel> isOpen)
    {
        var places = new List<DockPlace>();
        var dividers = new List<DockDivider>();
        if (IsShown(layout.Docked))
        {
            Lay(layout.Docked, room);
        }

        foreach (var floating in layout.Floating.Where(floating => IsShown(floating.Group)))
        {
            Add(floating.Group, FloatBounds(floating, room), floating);
        }

        return new DockPlaces(room, places, dividers);

        bool IsShown(DockNode node) => node.Panels.Any(panel => isOpen(panel));

        void Add(DockNode group, UiRect bounds, DockFloat? floating)
        {
            EditorPanel[] tabs = [.. group.Tabs.Where(panel => isOpen(panel))];
            var front = group.Front is { } wanted && tabs.Contains(wanted) ? wanted
                : group.Before is { } before && tabs.Contains(before) ? before
                : tabs[0];
            places.Add(new DockPlace(group, tabs, front, bounds, floating));
        }

        void Lay(DockNode node, UiRect bounds)
        {
            if (node.IsGroup)
            {
                Add(node, bounds, null);
                return;
            }

            DockNode[] shown = [.. node.Parts.Where(IsShown)];
            float length = node.Down ? bounds.Height : bounds.Width;
            float[] sizes = Sizes(shown, MathF.Max(length - EditorLayout.Line * (shown.Length - 1), 0f), isOpen);
            float at = node.Down ? bounds.Y : bounds.X;
            for (int i = 0; i < shown.Length; i++)
            {
                Lay(shown[i], Slice(at, sizes[i]));
                float end = at + sizes[i];
                if (i + 1 < shown.Length)
                {
                    dividers.Add(new DockDivider(node, shown[i], shown[i + 1], Slice(end, EditorLayout.Line), at, end + EditorLayout.Line + sizes[i + 1]));
                }

                at = end + EditorLayout.Line;
            }

            UiRect Slice(float from, float size) => node.Down ? new UiRect(bounds.X, from, bounds.Width, size) : new UiRect(from, bounds.Y, size, bounds.Height);
        }
    }

    /// <summary>
    /// How long each piece of a row or a column is. The one with the scene view in it gets what the others leave, so they
    /// keep their size when the window changes its own. Without the scene view that's the next best, or the last one.
    /// </summary>
    private static float[] Sizes(DockNode[] parts, float room, Predicate<EditorPanel> isOpen)
    {
        int stretching = Stretching
            .Select(panel => isOpen(panel) ? Array.FindIndex(parts, part => part.Panels.Contains(panel)) : -1)
            .Append(parts.Length - 1)
            .First(index => index >= 0);
        float[] sizes = [.. parts.Select((part, index) => index == stretching ? 0f : MathF.Max(part.Size, SmallestPart))];
        float others = sizes.Sum();
        float most = MathF.Max(room - SmallestPart, room / parts.Length * (parts.Length - 1));
        if (others > most)
        {
            sizes = [.. sizes.Select(size => MathF.Floor(size * most / others))];
            others = sizes.Sum();
        }

        sizes[stretching] = room - others;
        return sizes;
    }

    /// <summary>A window that floats, kept inside the room however small that has become. What's kept of it stays as it was.</summary>
    private static UiRect FloatBounds(DockFloat floating, UiRect room)
    {
        float width = MathF.Min(MathF.Max(floating.Width, SmallestFloat), room.Width);
        float height = MathF.Min(MathF.Max(floating.Height, SmallestFloat), room.Height);
        return new UiRect(
            room.X + Math.Clamp(floating.X, 0f, room.Width - width),
            room.Y + Math.Clamp(floating.Y, 0f, room.Height - height),
            width,
            height);
    }
}
