using Super.Ui;

namespace SuperEditor;

/// <summary>
/// The editor's search field. It's Super's search field made again from a text field, as only a text field can be told to
/// empty itself on Escape: a magnifying glass before the text, and a button after it once there's some.
/// </summary>
/// <param name="FieldId">The id of the field itself.</param>
/// <param name="ClearId">The id of the button that empties it.</param>
/// <param name="HasKeyboard">Whether it has the keyboard as it appears, and leaves the arrows and Enter to the window too.</param>
internal sealed record SearchBox(string Prompt, string Query, Action<string> Search, string FieldId, string ClearId, float Height = 28f, bool HasKeyboard = false) : UiView
{
    /// <summary>The room at each end of the field, for the glass and for the button.</summary>
    private const float Ends = 27f;

    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var clear = EditorLook.IconButton(IconName.Close, 12f, Ends, Height, "Clear", theme.Colors, () => Search("")).Id(ClearId);
        var field = new TextField(Prompt, Query, Search) { ClearsOnEscape = true, SharesKeys = HasKeyboard };
        return (HasKeyboard ? field.DefaultFocus() : field)
            .Id(FieldId)
            .SmallControls(theme, Height, inset: Ends)
            .Overlay(new HStack(VerticalAlignment.Center, 0f)
            {
                new Icon(IconName.Search).FontSize(13f).Foreground(Tone.Muted).Frame(Ends, Height),
                new Spacer(),
                Query.Length > 0 ? clear : null,
            });
    }
}
