using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Hierarchy;
using SuperEditor.Logging;

namespace SuperEditor;

/// <summary>What several of the editor's views look like, written down once so that they stay alike.</summary>
internal static class EditorLook
{
    /// <summary>The blue that marks what's selected in a list, and the badge over the scene view.</summary>
    public static readonly Color Accent = Color.Hex("#2B4C7E");

    private static readonly Color AccentHover = Color.Hex("#335A94");

    /// <summary>How many rows stay in sight above one a list scrolls to, so what it's under shows too.</summary>
    private const int RowsAbove = 3;

    /// <summary>Makes a view a row of a list that things are selected in, as wide as the list.</summary>
    public static UiView AsRow(this UiView content, float height, bool selected, bool hovered, ThemeColors colors) => content
        .Frame(height: height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
        .Background(selected ? (hovered ? AccentHover : Accent) : hovered ? colors.Hover : default);

    /// <summary>The colour of such a row's text, which is a little quieter while the row isn't selected.</summary>
    public static Color RowInk(bool selected, ThemeColors colors) =>
        selected ? colors.Foreground : colors.Foreground.Mix(colors.MutedForeground, 0.25f);

    /// <summary>
    /// The rows of a list along the side of the window, which scrolls to the one that was selected somewhere else, if
    /// any. A scroll view goes to its offset only when the number is another one, so every second reveal asks for a
    /// place a hair further down, and revealing the same row twice scrolls back to it twice.
    /// </summary>
    public static UiView Rows<T>(IReadOnlyList<T> rows, Func<T, UiView> view, Predicate<T> revealed, int reveals)
    {
        int at = rows.ToList().FindIndex(revealed);
        float? offset = at < 0 ? null : MathF.Max(at - RowsAbove, 0) * HierarchyPanel.RowHeight + (reveals % 2) * 0.01f;
        return new ScrollView(Offset: offset) { new LazyVStack<T>(rows, view, HierarchyPanel.RowHeight) };
    }

    /// <summary>Gives a view all the room there is, with what's in it at the top left.</summary>
    public static UiView Stretched(this UiView view) =>
        view.Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading);

    /// <summary>A panel down a side of the window: its header with this under it.</summary>
    public static UiView Panel(float width, UiView header, UiView? content, ThemeColors colors) => new VStack(HorizontalAlignment.Leading, 0f)
    {
        header,
        new Divider(),
        content,
    }
    .Frame(width: width, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
    .Background(colors.Surface);

    /// <summary>
    /// A panel along the bottom of the window, which takes no room while it's put away: a thin header with a button of
    /// its own and one that puts it away, and this under it.
    /// </summary>
    /// <param name="id">The panel's id, which is also what a sentence calls it.</param>
    public static UiView BottomPanel(bool open, string id, string title, LogButton button, Action close, UiView content, ThemeColors colors) => new VStack(HorizontalAlignment.Leading, 0f)
    {
        open ? new Divider() : null,
        open ? new VStack(HorizontalAlignment.Leading, 0f)
        {
            new HStack(VerticalAlignment.Center, 4f)
            {
                Title(title),
                new Spacer(),
                button,
                new LogButton($"{id}-close", "Close", $"Put the {id} away", close, new Icon(IconName.Close).FontSize(12f).Frame(width: 24f)),
            }
            .AsHeader(LogPanel.HeaderHeight),
            new Divider(),
            content,
        }
        .Frame(height: EditorLayout.LogHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.TopLeading)
        .Background(colors.Surface)
        .Id(id) : null,
    }
    .Frame(maxWidth: UiExtensions.Infinity);

    /// <summary>Makes a view the line over a panel.</summary>
    public static UiView AsHeader(this UiView line, float height = HierarchyPanel.HeaderHeight) =>
        line.Padding(0f, 6f, 0f, 12f).Frame(height: height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);

    /// <summary>What's clicked and leaves the keyboard where it is.</summary>
    public static UiView Clickable(Func<PressState, UiView> look, Action onClick) => new Pressable(look, onClick) { Focusable = false };

    /// <summary>An icon that's lit while the mouse is over what's clicked.</summary>
    public static UiView Icon(IconName icon, float size, PressState look, ThemeColors colors) =>
        new Icon(icon).FontSize(size).Foreground(look.Hovered ? colors.Foreground : colors.MutedForeground);

    /// <summary>A button that's an icon alone, which the keyboard goes past.</summary>
    public static UiView IconButton(IconName icon, float size, float width, float height, string label, ThemeColors colors, Action onClick) =>
        Clickable(look => Icon(icon, size, look, colors).Frame(width, height), onClick).Semantics(UiRole.Button, label);

    /// <summary>Gives the controls in a view a size that's smaller than Super's own.</summary>
    /// <param name="inset">The room before and after the text in a field, which takes three quarters of the padding controls have.</param>
    public static UiView SmallControls(this UiView view, Theme theme, float height, float? fontSize = null, float? inset = null)
    {
        var small = theme.Small;
        small = small with { Height = height, FontSize = fontSize ?? small.FontSize, Padding = inset / 0.75f ?? small.Padding };
        return view.ControlSize(ControlSize.Small).Theme(theme with { Small = small });
    }

    /// <summary>What a button's fill turns into while it's pressed.</summary>
    public static Color Pressed(Color fill, ThemeColors colors) => fill.Mix(colors.Background, 0.25f);

    /// <summary>The title of a panel, or of a part of one.</summary>
    public static UiView Title(string text) =>
        new Text(text).FontSize(12f).Weight(FontWeight.SemiBold).Foreground(Tone.Muted);

    /// <summary>A quiet text, such as one that says why nothing shows.</summary>
    public static UiView Note(string text, float size = 12f) => new Text(text).FontSize(size).Foreground(Tone.Muted);

    /// <summary>What a tooltip shows. One whose text can be long has a width it wraps at.</summary>
    public static UiView Tip(string text, ThemeColors colors, float? maxWidth = null)
    {
        var words = new Text(text).FontSize(12f).Foreground(colors.Foreground);
        return (maxWidth is null ? words : words.Frame(maxWidth: maxWidth, alignment: Alignment.Leading))
            .Padding(6f, 9f)
            .Background(colors.Surface)
            .Border(1f, colors.Border)
            .CornerRadius(5f);
    }

    /// <summary>Draws a circle's outline, laid in short lines as the canvas only has filled ones.</summary>
    public static void DrawRing(CanvasDrawing draw, Vector2 middle, float radius, Color ink, float width)
    {
        const int sides = 24;
        Span<Vector2> ring = stackalloc Vector2[sides + 1];
        for (int i = 0; i <= sides; i++)
        {
            ring[i] = middle + radius * Turned(i / (float)sides);
        }

        draw.Polyline(ring, ink, width);
    }

    /// <summary>The way that's this much of a whole turn clockwise from the right, one unit long.</summary>
    public static Vector2 Turned(float turns) => new(MathF.Cos(turns * MathF.Tau), MathF.Sin(turns * MathF.Tau));
}
