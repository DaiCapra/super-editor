using Super;
using Super.Ui;

namespace SuperEditor;

/// <summary>What several of the editor's views look like, written down once so that they stay alike.</summary>
internal static class EditorLook
{
    /// <summary>The blue that marks what's selected in a list, and the badge over the scene view.</summary>
    public static readonly Color Accent = Color.Hex("#2B4C7E");

    private static readonly Color AccentHover = Color.Hex("#335A94");

    /// <summary>What's behind a row of a list that things are selected in.</summary>
    public static Color RowFill(bool selected, bool hovered, ThemeColors colors) =>
        selected ? (hovered ? AccentHover : Accent) : hovered ? colors.Hover : default;

    /// <summary>The colour of such a row's text, which is a little quieter while the row isn't selected.</summary>
    public static Color RowInk(bool selected, ThemeColors colors) =>
        selected ? colors.Foreground : colors.Foreground.Mix(colors.MutedForeground, 0.25f);

    /// <summary>What a button's fill turns into while it's pressed.</summary>
    public static Color Pressed(Color fill, ThemeColors colors) => fill.Mix(colors.Background, 0.25f);

    /// <summary>The title of a panel, or of a part of one.</summary>
    public static UiView Title(string text) =>
        new Text(text).FontSize(12f).Weight(FontWeight.SemiBold).Foreground(Tone.Muted);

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
}
