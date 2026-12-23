using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor.Hierarchy;

/// <summary>One entity's row in the hierarchy.</summary>
internal sealed record HierarchyRowView(SceneSession Session, HierarchyRow Row) : UiView
{
    private const float Indent = 14f;
    private const float ArrowWidth = 18f;
    private const float GlyphSize = 12f;

    protected override UiView Build()
    {
        bool selected = Use(() => Session.Selected == Row.Path);
        var colors = Environment.Theme.Colors;
        return new Pressable(look =>
        {
            var ink = selected ? colors.Foreground : colors.MutedForeground;
            var row = new HStack(VerticalAlignment.Center, 6f)
            {
                Arrow(ink),
                new Canvas(draw => DrawKind(draw, Row.Kind, ink)).Frame(GlyphSize, GlyphSize),
                new Text(Row.Name).FontSize(13f).Foreground(EditorLook.RowInk(selected, colors)).LineLimit(1),
            };
            if (Row.Note is { } note)
            {
                row.Add(new Text(note).FontSize(12f).Foreground(colors.MutedForeground).LineLimit(1));
            }

            return row
                .Padding(0f, 8f, 0f, 6f + Row.Depth * Indent)
                .Frame(height: HierarchyPanel.RowHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
                .Background(EditorLook.RowFill(selected, look.Hovered, colors));
        }, () => Session.Select(Row.Path))
        {
            Focusable = false,
        }
        .Semantics(UiRole.Option, Row.Name, Row.Note, selected)
        .Id(HierarchyPanel.RowId(Row.Path));
    }

    /// <summary>The arrow that shows and hides the entity's children, or the room for one when it has none.</summary>
    private UiView Arrow(Color ink)
    {
        if (!Row.HasChildren)
        {
            return new VStack().Frame(width: ArrowWidth);
        }

        var colors = Environment.Theme.Colors;
        return new Pressable(
            look => new Icon(Row.Open ? IconName.ChevronDown : IconName.ChevronRight)
                .FontSize(12f)
                .Foreground(look.Hovered ? colors.Foreground : ink)
                .Frame(ArrowWidth, HierarchyPanel.RowHeight),
            () => Session.Toggle(Row.Path))
        {
            Focusable = false,
        }
        .Semantics(UiRole.Disclosure, Row.Name, isChecked: Row.Open)
        .Id(HierarchyPanel.ArrowId(Row.Path));
    }

    /// <summary>A small drawing that says what kind of thing the entity is.</summary>
    private static void DrawKind(CanvasDrawing draw, EntityKind kind, Color ink)
    {
        const float size = GlyphSize;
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
                draw.Line(new Vector2(size * 0.5f, size * 0.5f), new Vector2(size * 0.5f, size - 0.5f), ink, 1.2f);
                draw.Line(new Vector2(size * 0.5f, size * 0.5f), new Vector2(1f, size * 0.25f), ink, 1.2f);
                draw.Line(new Vector2(size * 0.5f, size * 0.5f), new Vector2(size - 1f, size * 0.25f), ink, 1.2f);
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
                draw.Circle(new Vector2(size * 0.5f, size * 0.5f), 2f, ink);
                break;
        }
    }
}
