using Super;
using Super.Ui;
using SuperEditor.Keyboard;
using SuperEditor.Logging;
using SuperEditor.Settings;

namespace SuperEditor.Docking;

/// <summary>
/// The panels where the layout has them, each group with its tabs over it, and the lines between them and the windows
/// that float. A panel is the same view wherever it goes, so it keeps how far it's scrolled and what's typed in it.
/// </summary>
/// <param name="Content">What a panel has under its tab.</param>
/// <param name="Actions">What a panel has at the end of the line with its tab while it shows, or null for nothing.</param>
/// <param name="Popups">What's told of the mouse over each part, to know when something else is open over them.</param>
public sealed record DockView(EditorPanels Panels, DockDrag Drag, Func<EditorPanel, UiView> Content, Func<EditorPanel, UiView?> Actions, PopupWatch Popups, EditorSettings Settings) : UiView
{
    /// <summary>How wide the strip is that a line between two pieces is dragged by.</summary>
    private const float Grip = 7f;

    /// <summary>The same for the edges of a window that floats, and how big its corner is.</summary>
    private const float Edge = 6f;
    private const float Corner = 16f;

    /// <summary>The id of the window that a panel is the first in, when it floats.</summary>
    public static string FloatId(EditorPanel panel) => $"float-{DockHeader.NameOf(panel)}";

    /// <summary>The id of the corner that window is resized by.</summary>
    public static string CornerId(EditorPanel panel) => FloatId(panel) + "-corner";

    /// <summary>The id of a line between two pieces, by its place in <see cref="DockPlaces.Dividers"/>.</summary>
    public static string DividerId(int index) => $"divider:{index}";

    protected override UiView Build()
    {
        var places = Use(() => Panels.Places);
        bool dragged = Use(() => Drag.Held is not null);
        var colors = Environment.Theme.Colors;
        var frames = new List<UiRect>();
        var views = new List<UiView>();
        var parts = new HashSet<string>();
        foreach (var place in places.Places.Where(place => place.Floating is null))
        {
            Group(place);
        }

        foreach (var (index, divider) in places.Dividers.Index())
        {
            Put(divider.Bounds, new VStack().Stretched().Background(colors.Border), (divider.Before, "line"));
            Put(Wider(divider), Handle($"divider {index}", new DividerHold(divider.Before, divider.After, divider.Holder.Down), DividerId(index)), (divider.Before, "grip"));
        }

        foreach (var place in places.Places.Where(place => place.Floating is not null))
        {
            var (floating, first) = (place.Floating!, place.Tabs[0]);
            Put(place.Bounds, Watched($"{FloatId(first)}", new VStack().Stretched().Background(colors.Surface).Border(1f, colors.Border).Shadow(Environment.Theme.Shadows.Large).Id(FloatId(first))), (floating, "window"));
            Group(place);
            var bounds = place.Bounds;
            Put(new UiRect(bounds.Right - Edge, bounds.Y, Edge, bounds.Height - Corner), Handle(FloatId(first) + " right", new FloatHold(floating, WindowEdges.Right), null), (floating, "right"));
            Put(new UiRect(bounds.X, bounds.Bottom - Edge, bounds.Width - Corner, Edge), Handle(FloatId(first) + " bottom", new FloatHold(floating, WindowEdges.Bottom), null), (floating, "bottom"));
            Put(
                new UiRect(bounds.Right - Corner, bounds.Bottom - Corner, Corner, Corner),
                Handle(FloatId(first) + " corner", new FloatHold(floating, WindowEdges.Right | WindowEdges.Bottom), CornerId(first)),
                (floating, "corner"));
        }

        if (dragged)
        {
            Put(places.Room, new DockOverlay(Panels, Drag).EndsDrags(Drag), "drag");
        }

        Popups.Keep("dock ", parts);
        return new DockArea(frames, places.Room) { views };

        void Put(UiRect frame, UiView view, object id)
        {
            frames.Add(frame);
            views.Add(view.Id(id));
        }

        void Group(DockPlace place)
        {
            // Rounding its corners, however little, is what keeps a view from being drawn outside its own place.
            var panel = Content(place.Front).CornerRadius(0.01f);

            // The scene view lets the mouse through, which it reads itself.
            Put(place.Inside, place.Front == EditorPanel.Scene ? panel : Watched(DockHeader.NameOf(place.Front), panel), place.Front);
            Put(place.Header with { Height = place.Header.Height + EditorLayout.Line }, Watched(DockHeader.TabId(place.Tabs[0]) + " header", new DockHeader(Panels, Drag, place, Actions, Settings)), place.Group);
        }

        UiView Watched(string name, UiView view)
        {
            parts.Add("dock " + name);
            return Popups.Part("dock " + name, view);
        }

        UiView Handle(string name, DockHold hold, string? id) => Watched(name, new DockHandle(Drag, hold, id));
    }

    private static UiRect Wider(DockDivider divider)
    {
        const float more = (Grip - EditorLayout.Line) / 2f;
        var line = divider.Bounds;
        return divider.Holder.Down
            ? line with { Y = line.Y - more, Height = Grip }
            : line with { X = line.X - more, Width = Grip };
    }
}

internal static class DockDrags
{
    /// <summary>
    /// Has a drag of a panel, a line or a window end when it's let go of over this view. It's for what takes the mouse anyway:
    /// round the whole window it would keep the mouse from the scene view.
    /// </summary>
    public static UiView EndsDrags(this UiView view, DockDrag drag) => view.DropTarget<DockHold>(_ => drag.Drop());
}

/// <summary>Puts each of its views at a place of its own.</summary>
/// <param name="Frames">The places, in interface units from the window's corner.</param>
/// <param name="Room">Where this view itself is, in the same units.</param>
internal sealed record DockArea(IReadOnlyList<UiRect> Frames, UiRect Room) : LayoutView
{
    protected override UiSize Measure(LayoutChildren children, Proposal proposal) => new(Known(proposal.Width, Room.Width), Known(proposal.Height, Room.Height));

    protected override void Place(LayoutChildren children, UiRect frame)
    {
        for (int i = 0; i < children.Count; i++)
        {
            children.Place(i, Frames[i] with { X = Frames[i].X - Room.X + frame.X, Y = Frames[i].Y - Room.Y + frame.Y });
        }
    }

    private static float Known(float? offered, float otherwise) => offered is { } length && float.IsFinite(length) ? length : otherwise;
}

/// <summary>The line over a group: a tab for each of its panels, and what the one that shows has to say or do.</summary>
public sealed record DockHeader(EditorPanels Panels, DockDrag Drag, DockPlace Place, Func<EditorPanel, UiView?> Actions, EditorSettings Settings) : UiView
{
    public static string NameOf(EditorPanel panel) => panel.ToString().ToLowerInvariant();

    /// <summary>The id of a panel's tab.</summary>
    public static string TabId(EditorPanel panel) => "tab-" + NameOf(panel);

    /// <summary>The id of the line over the group whose first panel this is.</summary>
    public static string HeaderId(EditorPanel first) => "tabs-" + NameOf(first);

    /// <summary>The id of the button that puts a panel away.</summary>
    public static string CloseId(EditorPanel panel) => NameOf(panel) + "-close";

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        var front = Place.Front;
        bool closes = Place.Floating is not null || front is EditorPanel.Log or EditorPanel.Problems;
        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            new HStack(VerticalAlignment.Center, 12f)
            {
                Place.Tabs.Select(panel => Tab(panel, colors)),
                new Spacer(),
                Actions(front)?.Id((front, "actions")),
                closes ? new LogButton(CloseId(front), "Close", $"Put the {NameOf(front)} away", () => PutAway(front), new Icon(IconName.Close).FontSize(12f).Frame(width: 24f)) : null,
            }
            .AsHeader()
            .Background(colors.Surface)
            .Draggable(start => Pressed(start.Button, front, () => Place.Floating is { } floating ? Raised(floating) : new PanelHold(front)), _ => new DockCarried(Drag))
            .Id(HeaderId(Place.Tabs[0])),
            new Divider(),
        };
    }

    private UiView Tab(EditorPanel panel, ThemeColors colors)
    {
        var shows = panel switch { EditorPanel.Scene => Shortcuts.SceneTab, EditorPanel.Game => Shortcuts.GameTab, _ => null };
        string? keys = Use(() => shows?.In(Settings))?.ToString();
        var tab = EditorLook.Tab(panel.ToString(), panel == Place.Front, () => Panels.Show(panel), colors)
            .ContextMenu(Menu(panel))
            .Draggable(start => Pressed(start.Button, panel, () => new PanelHold(panel)), _ => new DockCarried(Drag));
        return (keys is null ? tab : tab.Tooltip(EditorLook.Tip(shows!.Label, colors, keys: keys))).Id(TabId(panel));
    }

    /// <summary>
    /// What a press on a tab or on the line with the tabs takes hold of. The middle button holds nothing and puts the
    /// panel away, as the interface says nothing of its clicks but that it went down.
    /// </summary>
    private DockHold? Pressed(MouseButton button, EditorPanel panel, Func<DockHold> hold)
    {
        if (button == MouseButton.Middle)
        {
            PutAway(panel);
        }

        return button == MouseButton.Left ? Drag.Grab(hold()) : null;
    }

    private MenuItem[] Menu(EditorPanel panel) =>
    [
        Panels.IsFloating(panel)
            ? new MenuItem("Dock", () => Panels.Dock(panel))
            : new MenuItem("Float", () => Panels.Float(panel)) { Disabled = !DockLayout.CanFloat(panel) },
        new MenuItem("Close", () => PutAway(panel)),
    ];

    private void PutAway(EditorPanel panel)
    {
        if (panel is EditorPanel.Log or EditorPanel.Problems)
        {
            Panels.PutAway(panel);
        }
        else
        {
            Panels.Close(panel);
        }
    }

    private FloatHold Raised(DockFloat floating)
    {
        Panels.Raise(floating);
        return new FloatHold(floating, WindowEdges.None);
    }
}

/// <summary>A strip that something is dragged by, which lights up under the mouse.</summary>
internal sealed record DockHandle(DockDrag Drag, DockHold Hold, string? HandleId) : UiView
{
    protected override UiView Build()
    {
        bool held = Use(() => Drag.Held == Hold);
        var primary = Environment.Theme.Colors.Primary;
        var strip = new Hoverable(inside => new VStack().Stretched().Background(held || inside ? primary with { A = 0.5f } : default))
            .Draggable(start => start.Button != MouseButton.Left ? null : Drag.Grab(Hold), _ => new DockCarried(Drag));
        return HandleId is { } id ? strip.Id(id) : strip;
    }
}

/// <summary>What's under the mouse during a drag: the name of a panel, and nothing for a line or a window, which move themselves.</summary>
internal sealed record DockCarried(DockDrag Drag) : UiView
{
    protected override UiView Build()
    {
        // The interface only makes this once the mouse has gone far enough for a drag, which it tells no other way.
        Use(() =>
        {
            Drag.Move();
            return 0;
        });
        var panel = Use(() => Drag.Panel);
        return panel is { } carried ? EditorLook.Tip(carried.ToString(), Environment.Theme.Colors) : new Spacer().Frame(0f, 0f);
    }
}

/// <summary>
/// What lies over all the panels during a drag: it keeps the mouse from them, and for a panel it shows the guides and the
/// part of the window it would get.
/// </summary>
public sealed record DockOverlay(EditorPanels Panels, DockDrag Drag) : UiView
{
    public const string SpotId = "dock-spot";

    /// <summary>The id of the guide for a side, of the group under the mouse or of the whole room.</summary>
    public static string GuideId(DockSide side, bool room) => $"dock-{(room ? "room-" : "")}{side.ToString().ToLowerInvariant()}";

    protected override UiView Build()
    {
        var guides = Use(() => Drag.Guides);
        var spot = Use(() => Drag.Spot);
        var room = Use(() => Panels.Room);
        var colors = Environment.Theme.Colors;

        // A click here is of a mouse that let go without anyone hearing of it.
        var frames = new List<UiRect> { room };
        var views = new List<UiView> { new VStack().Stretched().OnClick(Drag.GiveUp).Id("catch") };
        if (spot is not null)
        {
            frames.Add(spot.Bounds);
            views.Add(new VStack().Stretched().Background(colors.Primary with { A = 0.22f }).Border(1f, colors.Primary).IgnoresPointer().Id(SpotId));
        }

        foreach (var guide in guides)
        {
            frames.Add(guide.Bounds);
            views.Add(Guide(guide, guide.Spot == spot, colors).IgnoresPointer().Id(GuideId(guide.Spot.Side, guide.Spot.Place is null)));
        }

        return new DockArea(frames, room) { views };
    }

    /// <summary>A small window with the part of it filled that the panel gets.</summary>
    private static UiView Guide(DockGuide guide, bool lit, ThemeColors colors) => new Canvas(draw =>
    {
        const float inset = 8f;
        var (width, height) = (draw.Size.Width - 2f * inset, draw.Size.Height - 2f * inset);
        var ink = lit ? colors.PrimaryForeground : colors.Foreground;
        draw.Rectangle(new UiRect(inset, inset, width, height), ink with { A = 0.25f });
        draw.Rectangle(guide.Spot.Side switch
        {
            DockSide.Left => new UiRect(inset, inset, width / 2f, height),
            DockSide.Right => new UiRect(inset + width / 2f, inset, width / 2f, height),
            DockSide.Top => new UiRect(inset, inset, width, height / 2f),
            DockSide.Bottom => new UiRect(inset, inset + height / 2f, width, height / 2f),
            _ => new UiRect(inset, inset, width, height),
        }, ink);
    })
    .Stretched()
    .Background(lit ? colors.Primary : colors.Surface)
    .Border(1f, lit ? colors.Primary : colors.Border)
    .CornerRadius(5f);
}
