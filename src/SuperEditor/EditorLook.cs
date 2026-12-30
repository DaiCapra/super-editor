using Super;
using Super.Ui;
using SuperEditor.Fonts;
using SuperEditor.Hierarchy;
using SuperEditor.Logging;

namespace SuperEditor;

/// <summary>What several of the editor's views look like, written down once so that they stay alike.</summary>
internal static class EditorLook
{
    /// <summary>
    /// The theme of the editor's windows: Super's dark one, with nothing animated, a quiet edge round what's typed in and
    /// blue round what has the keyboard. Super draws a wide band round a field in the same colour, so it's see-through.
    /// </summary>
    public static readonly Theme Theme = Super.Ui.Theme.Dark with
    {
        Motion = ThemeMotion.None,
        Colors = Super.Ui.Theme.Dark.Colors with { Input = Color.Hex("#303036"), Ring = Color.Hex("#5B9BFF", 0.55f) },
    };

    /// <summary>The quiet blue that marks what's selected in a list, and the badge over the scene view.</summary>
    public static readonly Color Accent = Color.Hex("#2D3B4F");

    private static readonly Color AccentHover = Color.Hex("#36475E");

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

    /// <summary>What a panel of the window has under its tab, over all the room there is.</summary>
    public static UiView Panel(UiView? content, ThemeColors colors) => new VStack(HorizontalAlignment.Leading, 0f) { content }
        .Stretched()
        .Background(colors.Surface);

    /// <summary>Makes a view the line over a panel.</summary>
    public static UiView AsHeader(this UiView line, float height = HierarchyPanel.HeaderHeight) =>
        line.Padding(0f, 6f, 0f, 12f).Frame(height: height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);

    /// <summary>What's clicked and leaves the keyboard where it is.</summary>
    public static UiView Clickable(Func<PressState, UiView> look, Action onClick) => new Pressable(look, onClick) { Focusable = false };

    /// <summary>One of the titles in a row that choose what shows under them, with a line under the one that does.</summary>
    public static UiView Tab(string title, bool shown, Action show, ThemeColors colors) => Clickable(
        look => new Text(title)
            .AsTitle(12f)
            .Foreground(shown || look.Hovered ? colors.Foreground : colors.MutedForeground)
            .LineLimit(1)
            .Frame(minHeight: 24f)
            .Overlay(new Rectangle().Fill(shown ? colors.Primary : default).Frame(height: 2f), Alignment.Bottom),
        show)
        .Semantics(UiRole.Tab, title, isChecked: shown);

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
        new Text(text).AsTitle(12f).Foreground(Tone.Muted);

    /// <summary>A quiet text, such as one that says why nothing shows.</summary>
    public static UiView Note(string text, float size = 12f) => new Text(text).FontSize(size).Foreground(Tone.Muted);

    /// <summary>A shortcut's keys, as they show in a tooltip and in the settings window.</summary>
    public static UiView Keys(string keys, ThemeColors colors) => new Text(keys)
        .FontSize(11f)
        .Foreground(colors.MutedForeground)
        .LineLimit(1)
        .Padding(5f, 1f)
        .Background(colors.Raised)
        .Border(1f, colors.Border)
        .CornerRadius(3f);

    /// <summary>What a tooltip shows. One whose text can be long has a width it wraps at.</summary>
    /// <param name="keys">The keys of the shortcut that does the same, after the text, or null for none.</param>
    public static UiView Tip(string text, ThemeColors colors, float? maxWidth = null, string? keys = null)
    {
        var words = new Text(text).FontSize(12f).Foreground(colors.Foreground);
        var said = maxWidth is null ? words : words.Frame(maxWidth: maxWidth, alignment: Alignment.Leading);
        return (keys is null ? said : new HStack(VerticalAlignment.Center, 8f) { said, Keys(keys, colors).LayoutPriority(1f) })
            .Padding(6f, 9f)
            .Background(colors.Surface)
            .Border(1f, colors.Border)
            .CornerRadius(5f);
    }
}
