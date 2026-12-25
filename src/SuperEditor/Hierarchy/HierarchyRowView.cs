using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor.Hierarchy;

/// <summary>The entity a drag in the hierarchy carries.</summary>
internal sealed record CarriedEntity(string Path);

/// <summary>One entity's row in the hierarchy, with a field in place of its name while that's being typed.</summary>
internal sealed record HierarchyRowView(SceneSession Session, HierarchyEdits Edits, HierarchyRow Row) : UiView
{
    private const float Indent = 14f;
    private const float ArrowWidth = 18f;
    private const float GlyphSize = 12f;

    protected override UiView Build()
    {
        bool selected = Use(() => Session.Selected == Row.Path);
        var colors = Environment.Theme.Colors;
        if (Row.Placed)
        {
            // It's the placed scene's own, so a click selects the entity of this scene that brought it here.
            var faint = new Text(Row.Name).FontSize(13f).Foreground(colors.MutedForeground).LineLimit(1);
            return EditorLook.Clickable(look => Line(faint, selected: false, look.Hovered, colors), () => Session.Select(Scenes.WholeScene.OwnerOf(Row.Path)))
                .Semantics(UiRole.Option, Row.Name, "In a placed scene")
                .Id(HierarchyPanel.RowId(Row.Path));
        }

        if (Use(() => Edits.Renaming == Row.Path))
        {
            return Line(new NameField(Edits, Row.Name, HierarchyPanel.NameId), selected, hovered: false, colors).Id(HierarchyPanel.RowId(Row.Path));
        }

        var name = new Text(Row.Name).FontSize(13f).Foreground(EditorLook.RowInk(selected, colors)).LineLimit(1);
        return EditorLook.Clickable(look => Line(name, selected, look.Hovered, colors), () => Session.Select(Row.Path))
            .Semantics(UiRole.Option, Row.Name, Row.Note, selected)
            .Draggable(new CarriedEntity(Row.Path), EditorLook.Tip(Row.Name, colors))
            .DropTarget<CarriedEntity>(carried => Edits.Move(carried.Path, Row.Path), carried => HierarchyEdits.CanMove(carried.Path, Row.Path))
            .ContextMenu(Actions())
            .Id(HierarchyPanel.RowId(Row.Path));
    }

    /// <summary>What can be done with the entity.</summary>
    private MenuItem[] Actions() =>
    [
        new MenuItem("Rename", () => Edits.Rename(Row.Path)) { Shortcut = "F2" },
        new MenuItem("Duplicate", () => Edits.Duplicate(Row.Path)) { Shortcut = "Ctrl+D" },
        new MenuItem("Add an entity under it", () => Edits.Add(Row.Path)),
        new MenuItem("Move to the top", () => Edits.Move(Row.Path, null)) { Disabled = !HierarchyEdits.CanMove(Row.Path, null) },
        MenuItem.Divider,
        new MenuItem("Delete", () => Edits.Remove(Row.Path)) { Shortcut = "Del", Destructive = true },
    ];

    /// <summary>The row: the arrow, the drawing of what the entity is, its name or the field for that, and its note.</summary>
    private UiView Line(UiView name, bool selected, bool hovered, ThemeColors colors)
    {
        var ink = selected ? colors.Foreground : colors.MutedForeground;
        return new HStack(VerticalAlignment.Center, 6f)
        {
            Arrow(ink),
            new Canvas(draw => DrawKind(draw, Row.Kind, ink)).Frame(GlyphSize, GlyphSize),
            name,
            Row.Note is { } note ? new Text(note).FontSize(12f).Foreground(colors.MutedForeground).LineLimit(1) : null,
        }
        .Padding(0f, 8f, 0f, 6f + Row.Depth * Indent)
        .AsRow(HierarchyPanel.RowHeight, selected, hovered, colors);
    }

    /// <summary>The arrow that shows and hides the entity's children, or the room for one when it has none.</summary>
    private UiView Arrow(Color ink)
    {
        if (!Row.HasChildren)
        {
            return new VStack().Frame(width: ArrowWidth);
        }

        var colors = Environment.Theme.Colors;
        return EditorLook.Clickable(
            look => new Icon(Row.Open ? IconName.ChevronDown : IconName.ChevronRight)
                .FontSize(12f)
                .Foreground(look.Hovered ? colors.Foreground : ink)
                .Frame(ArrowWidth, HierarchyPanel.RowHeight),
            () => Session.Toggle(Row.Path))
            .Semantics(UiRole.Disclosure, Row.Name, isChecked: Row.Open)
            .Id(HierarchyPanel.ArrowId(Row.Path));
    }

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
