using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor.Hierarchy;

/// <summary>The entity a drag in the hierarchy carries. When it's one of several selected ones, they all go where it goes.</summary>
internal sealed record CarriedEntity(string Path);

/// <summary>
/// What a click on an entity's row does: it selects the entity, with Ctrl it adds it to the selected ones or takes it
/// out, and with Shift it selects every row from the last one clicked to this one.
/// </summary>
public sealed class HierarchyClicks(Input input, SceneSession session)
{
    public void Click(string path)
    {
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
            var faint = new Text(Row.Name).FontSize(13f).Foreground(colors.MutedForeground).LineLimit(1);
            return EditorLook.Clickable(look => Line(faint, selected: false, look.Hovered, colors), () => Clicks.Click(Scenes.WholeScene.OwnerOf(Row.Path)))
                .Semantics(UiRole.Option, Row.Name, "In a placed scene")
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

    /// <summary>What can be done with the entity. On one of several that are selected, all but the first and the fourth are of them all.</summary>
    /// <param name="all">The entities that take everything selected along when they're copied, moved or removed.</param>
    /// <param name="each">Every selected entity, as each is snapped by itself, also one under another.</param>
    private MenuItem[] Actions(IReadOnlyList<string> all, IReadOnlyList<string> each) =>
    [
        new MenuItem("Rename", () => Edits.Rename(Row.Path)) { Shortcut = "F2" },
        new MenuItem("Duplicate", () => Edits.Duplicate(all)) { Shortcut = "Ctrl+D" },
        new MenuItem("Snap to grid", () => Edits.Snap(each)) { Shortcut = "Ctrl+G", Disabled = !each.Any(Edits.CanSnap) },
        new MenuItem("Add an entity under it", () => Edits.Add(Row.Path)),
        new MenuItem("Move to the top", () => Edits.Move(all, null)) { Disabled = !HierarchyEdits.CanMove(all, null) },
        MenuItem.Divider,
        new MenuItem(all.Count == 1 ? "Delete" : $"Delete {all.Count} entities", () => Edits.Remove(all)) { Shortcut = "Del", Destructive = true },
    ];

    /// <summary>The row: the arrow, the drawing of what the entity is, its name or the field for that, and its note.</summary>
    private UiView Line(UiView name, bool selected, bool hovered, ThemeColors colors) =>
        TreeRow.Line(Row.HasChildren ? TreeRow.Arrow(Row.Name, Row.Open, selected, () => Session.Toggle(Row.Path), colors).Id(HierarchyPanel.ArrowId(Row.Path)) : null,
            Row.Kind, name, Row.Note, Row.Depth, selected, hovered, colors);
}

/// <summary>What a row looks like in a tree of entities, those of a scene or of the running game.</summary>
internal static class TreeRow
{
    private const float Indent = 14f;
    private const float ArrowWidth = 18f;
    private const float GlyphSize = 12f;

    /// <param name="arrow">The arrow that shows and hides the entity's children, or null for one that has none.</param>
    public static UiView Line(UiView? arrow, EntityKind kind, UiView name, string? note, int depth, bool selected, bool hovered, ThemeColors colors)
    {
        var ink = Ink(selected, colors);
        return new HStack(VerticalAlignment.Center, 6f)
        {
            arrow ?? new VStack().Frame(width: ArrowWidth),
            new Canvas(draw => DrawKind(draw, kind, ink)).Frame(GlyphSize, GlyphSize),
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

    /// <summary>A small drawing that says what kind of thing the entity is.</summary>
    private static void DrawKind(CanvasDrawing draw, EntityKind kind, Color ink)
    {
        const float size = GlyphSize;
        var middle = new Vector2(size * 0.5f, size * 0.5f);
        switch (kind)
        {
            case EntityKind.Model:
                // A box seen from above its corner: the outline, and the three edges that meet in front.
                Span<Vector2> outline =
                [
                    new(size * 0.5f, 0.5f), new(size - 1f, size * 0.25f), new(size - 1f, size * 0.75f),
                    new(size * 0.5f, size - 0.5f), new(1f, size * 0.75f), new(1f, size * 0.25f), new(size * 0.5f, 0.5f),
                ];
                draw.Polyline(outline, ink, 1.2f);
                draw.Line(middle, new Vector2(size * 0.5f, size - 0.5f), ink, 1.2f);
                draw.Line(middle, new Vector2(1f, size * 0.25f), ink, 1.2f);
                draw.Line(middle, new Vector2(size - 1f, size * 0.25f), ink, 1.2f);
                break;
            case EntityKind.Place:
                // Three axes from one corner, as the scene view draws a place with nothing to show at it.
                var origin = new Vector2(3.5f, size - 3.5f);
                draw.Line(origin, new Vector2(origin.X, 1f), ink, 1.2f);
                draw.Line(origin, new Vector2(size - 1f, origin.Y), ink, 1.2f);
                draw.Line(origin, new Vector2(1f, size - 1f), ink, 1.2f);
                break;
            case EntityKind.Scene:
                // A frame with a thing in it: a scene placed in this one.
                draw.Rectangle(new UiRect(1f, 1f, size - 2f, 1.2f), ink);
                draw.Rectangle(new UiRect(1f, size - 2.2f, size - 2f, 1.2f), ink);
                draw.Rectangle(new UiRect(1f, 1f, 1.2f, size - 2f), ink);
                draw.Rectangle(new UiRect(size - 2.2f, 1f, 1.2f, size - 2f), ink);
                draw.Rectangle(new UiRect(size * 0.5f - 1.5f, size * 0.5f - 1.5f, 3f, 3f), ink);
                break;
            default:
                draw.Circle(middle, 2f, ink);
                break;
        }
    }
}
