using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Icons;

namespace SuperEditor.Hierarchy;

/// <summary>The entity a drag in the hierarchy carries. When it's one of several selected ones, they all go where it goes.</summary>
internal sealed record CarriedEntity(string Path);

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

/// <summary>One entity's row in the hierarchy, with a field in place of its name while that's being typed.</summary>
internal sealed record HierarchyRowView(SceneSession Session, HierarchyEdits Edits, HierarchyClicks Clicks, HierarchyRow Row) : UiView
{
    protected override UiView Build()
    {
        // What the menu and a drag are of is other entities when others are selected along with this one.
        bool selected = Use(() => Session.IsSelected(Row.Path) ? Session.Selection : null) is not null;
        var colors = Environment.Theme.Colors;
        if (Row.Placed)
        {
            // It's the placed scene's own, so a click selects the entity of this scene that brought it here.
            string owner = Scenes.WholeScene.OwnerOf(Row.Path);
            string inside = Scenes.WholeScene.PathInside(Row.Path)!;
            var faint = new Text(Row.Name).FontSize(13f).Foreground(Row.TakenOut ? colors.MutedForeground with { A = 0.5f } : colors.MutedForeground).LineLimit(1);
            var action = Row.TakenOut
                ? new MenuItem($"Put back in {owner}", () => Edits.PutBack(owner, inside))
                : new MenuItem($"Take out of {owner}", () => Edits.TakeOut(owner, inside));
            return EditorLook.Clickable(look => Line(faint, selected: false, look.Hovered, colors), () => Clicks.Click(owner, Row.Path))
                .Semantics(UiRole.Option, Row.Name, Row.TakenOut ? "Taken out of a placed scene" : "In a placed scene")
                .ContextMenu([action])
                .Id(HierarchyPanel.RowId(Row.Path));
        }

        if (Use(() => Edits.Renaming == Row.Path))
        {
            return Line(new NameField(Edits, Row.Name, HierarchyPanel.NameId), selected, hovered: false, colors).Id(HierarchyPanel.RowId(Row.Path));
        }

        var name = new Text(Row.Name).FontSize(13f).Foreground(EditorLook.RowInk(selected, colors)).LineLimit(1);
        var all = Edits.With(Row.Path);
        return EditorLook.Clickable(look => Line(name, selected, look.Hovered, colors), () => Clicks.Click(Row.Path))
            .Semantics(UiRole.Option, Row.Name, Row.Note, selected)
            .Draggable(new CarriedEntity(Row.Path), EditorLook.Tip(all.Count > 1 ? $"{all.Count} entities" : Row.Name, colors))
            .DropTarget<CarriedEntity>(dropped => Edits.Move(Edits.With(dropped.Path), Row.Path), dropped => HierarchyEdits.CanMove(Edits.With(dropped.Path), Row.Path))
            .ContextMenu(Actions(all, selected ? Session.Selection : all))
            .Id(HierarchyPanel.RowId(Row.Path));
    }

    /// <summary>What can be done with the entity. On one of several that are selected, all but renaming it, adding under it and what's done with scenes are of them all.</summary>
    /// <param name="all">The entities that take everything selected along when they're copied, moved or removed.</param>
    /// <param name="each">Every selected entity, as each is snapped by itself, also one under another.</param>
    private MenuItem[] Actions(IReadOnlyList<string> all, IReadOnlyList<string> each) =>
    [
        new MenuItem("Rename", () => Edits.Rename(Row.Path)) { Shortcut = "F2" },
        new MenuItem("Duplicate", () => Edits.Duplicate(all)) { Shortcut = "Ctrl+D" },
        new MenuItem("Snap to grid", () => Edits.Snap(each)) { Shortcut = "Ctrl+G", Disabled = !each.Any(Edits.CanSnap) },
        new MenuItem("Add an entity under it", () => Edits.Add(Row.Path)),
        .. Edits.OpensOn(Row.Path) is { } placed ? [new MenuItem($"Open {placed}", () => Session.Open(placed))] : Array.Empty<MenuItem>(),
        new MenuItem("Make this a scene", () => Edits.MakeScene(Row.Path)),
        new MenuItem("Move to the top", () => Edits.Move(all, null)) { Disabled = !HierarchyEdits.CanMove(all, null) },
        MenuItem.Divider,
        new MenuItem(all.Count == 1 ? "Delete" : $"Delete {all.Count} entities", () => Edits.Remove(all)) { Shortcut = "Del", Destructive = true },
    ];

    /// <summary>The row: the arrow, the icon of what the entity is, its name or the field for that, and its note.</summary>
    private UiView Line(UiView name, bool selected, bool hovered, ThemeColors colors) =>
        TreeRow.Line(Row.HasChildren ? TreeRow.Arrow(Row.Name, Row.Open, selected, () => Session.Toggle(Row.Path), colors).Id(HierarchyPanel.ArrowId(Row.Path)) : null,
            Row.Kind, name, Row.Note, Row.Depth, selected, hovered, colors);
}

/// <summary>What a row looks like in a tree of entities, those of a scene or of the running game.</summary>
internal static class TreeRow
{
    private const float Indent = 14f;
    private const float ArrowWidth = 18f;
    private const float IconSize = 14f;

    /// <param name="arrow">The arrow that shows and hides the entity's children, or null for one that has none.</param>
    public static UiView Line(UiView? arrow, EntityKind kind, UiView name, string? note, int depth, bool selected, bool hovered, ThemeColors colors)
    {
        var ink = Ink(selected, colors);
        return new HStack(VerticalAlignment.Center, 6f)
        {
            arrow ?? new VStack().Frame(width: ArrowWidth),
            KindIcon(kind, ink),
            name,
            note is null ? null : new Text(note).FontSize(12f).Foreground(colors.MutedForeground).LineLimit(1),
        }
        .Padding(0f, 8f, 0f, 6f + depth * Indent)
        .AsRow(HierarchyPanel.RowHeight, selected, hovered, colors);
    }

    public static UiView Arrow(string name, bool open, bool selected, Action toggle, ThemeColors colors) => EditorLook.Clickable(
        look => new Icon(open ? IconName.ChevronDown : IconName.ChevronRight)
            .FontSize(12f)
            .Foreground(look.Hovered ? colors.Foreground : Ink(selected, colors))
            .Frame(ArrowWidth, HierarchyPanel.RowHeight),
        toggle)
        .Semantics(UiRole.Disclosure, name, isChecked: open);

    private static Color Ink(bool selected, ThemeColors colors) => selected ? colors.Foreground : colors.MutedForeground;

    /// <summary>An icon that says what kind of thing the entity is.</summary>
    private static UiView KindIcon(EntityKind kind, Color ink) => kind switch
    {
        EntityKind.Model => EditorIcons.View(EditorIcon.Box, IconSize, ink),
        EntityKind.Place => EditorIcons.View(EditorIcon.Axes, IconSize, ink),
        EntityKind.Scene => EditorIcons.View(EditorIcon.Clapperboard, IconSize, ink),
        _ => new Canvas(draw => draw.Circle(new Vector2(IconSize / 2f), 2f, ink)).Frame(IconSize, IconSize),
    };
}
