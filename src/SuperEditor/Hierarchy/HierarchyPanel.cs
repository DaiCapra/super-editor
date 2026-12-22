using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor.Hierarchy;

/// <summary>
/// The hierarchy: the open scene's entities as a tree, each under its parent, with the one that's selected marked.
/// A click selects an entity and the arrow beside one with children shows or hides them.
/// </summary>
public sealed record HierarchyPanel(SceneSession Session) : UiView
{
    public const float RowHeight = 24f;
    public const float HeaderHeight = 36f;

    /// <summary>How many rows stay in sight above one the list scrolls to, so what it's under shows too.</summary>
    private const int RowsAbove = 3;

    /// <summary>The id of the row for the entity at a path.</summary>
    public static string RowId(string path) => "entity:" + path;

    /// <summary>The id of the arrow that shows and hides the children of the entity at a path.</summary>
    public static string ArrowId(string path) => "fold:" + path;

    protected override UiView Build()
    {
        // The rows are other rows after the files are read again and after something is folded.
        Use(() => Session.Revision);
        Use(() => Session.Folds);
        int reveals = Use(() => Session.Reveals);
        var names = Use(() => Session.Names);

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            Header(names),
            new Divider(),
            Tree(reveals),
        }
        .Frame(width: EditorLayout.HierarchyWidth, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
        .Background(Environment.Theme.Colors.Surface)
        .Id("hierarchy");
    }

    private UiView Header(IReadOnlyList<string> names)
    {
        var row = new HStack(VerticalAlignment.Center, 8f)
        {
            new Text("Hierarchy").FontSize(12f).Weight(FontWeight.SemiBold).Foreground(Tone.Muted),
            new Spacer(),
        };

        // With no other scene there's nothing to choose between, and the scene view already says which is open.
        if (Session.Name is { } open && names.Any(name => name != open))
        {
            var scenes = names.Select(name => new MenuItem(name, () => Session.Open(name)) { Checked = name == open }).ToArray();
            row.Add(new Menu(open, scenes).ControlSize(ControlSize.Small).Id("scenes"));
        }

        return row.Padding(0f, 6f, 0f, 12f).Frame(height: HeaderHeight, maxWidth: UiExtensions.Infinity);
    }

    private UiView Tree(int reveals)
    {
        if (Session.Name is null)
        {
            return Note(Session.Folder is null ? "No scene is open." : "This project has no scenes yet.");
        }

        if (Session.Scene is null)
        {
            return Note("The scene couldn't be read.");
        }

        var rows = Session.Rows;
        if (rows.Count == 0)
        {
            return Note("The scene has no entities.");
        }

        return new ScrollView(Offset: RevealOffset(rows, reveals))
        {
            new LazyVStack<HierarchyRow>(rows, row => new HierarchyRowView(Session, row), RowHeight),
        }
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading);
    }

    /// <summary>
    /// How far down the list is scrolled to show the entity that was selected elsewhere, or null when none was. A
    /// scroll view goes to its offset only when the number is another one, so every second reveal asks for a place a
    /// hair further down, and selecting the same entity twice scrolls back to it twice.
    /// </summary>
    private float? RevealOffset(IReadOnlyList<HierarchyRow> rows, int reveals)
    {
        if (Session.Revealed is not { } path)
        {
            return null;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Path == path)
            {
                return MathF.Max(i - RowsAbove, 0) * RowHeight + (reveals % 2) * 0.01f;
            }
        }

        return null;
    }

    private static UiView Note(string text) =>
        new Text(text).FontSize(13f).Foreground(Tone.Muted).Padding(12f).Id("hierarchy-note");
}

/// <summary>One entity's row in the hierarchy.</summary>
internal sealed record HierarchyRowView(SceneSession Session, HierarchyRow Row) : UiView
{
    private const float Indent = 14f;
    private const float ArrowWidth = 18f;
    private const float GlyphSize = 12f;

    private static readonly Color SelectedFill = Color.Hex("#2B4C7E");
    private static readonly Color SelectedHover = Color.Hex("#335A94");

    protected override UiView Build()
    {
        bool selected = Use(() => Session.Selected == Row.Path);
        var colors = Environment.Theme.Colors;
        return new Pressable(look =>
        {
            var fill = selected ? (look.Hovered ? SelectedHover : SelectedFill) : look.Hovered ? colors.Hover : default;
            var ink = selected ? colors.Foreground : colors.MutedForeground;
            var row = new HStack(VerticalAlignment.Center, 6f)
            {
                Arrow(ink),
                new Canvas(draw => DrawKind(draw, Row.Kind, ink)).Frame(GlyphSize, GlyphSize),
                new Text(Row.Name).FontSize(13f).Foreground(selected ? colors.Foreground : colors.Foreground.Mix(colors.MutedForeground, 0.25f)).LineLimit(1),
            };
            if (Row.Note is { } note)
            {
                row.Add(new Text(note).FontSize(12f).Foreground(colors.MutedForeground).LineLimit(1));
            }

            return row
                .Padding(0f, 8f, 0f, 6f + Row.Depth * Indent)
                .Frame(height: HierarchyPanel.RowHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
                .Background(fill);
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
