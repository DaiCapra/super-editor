using Super.Ui;

namespace SuperEditor.Settings;

/// <summary>
/// The settings window's search field. It's Super's search field made again from a text field, as only a text field can
/// be told to empty itself on Escape: a magnifying glass before the text, and a button after it once there's some.
/// </summary>
internal sealed record SettingsWindowSearch(SettingsWindowState State, string Query) : UiView
{
    private const float Height = 28f;

    /// <summary>The room at each end of the field, for the glass and for the button.</summary>
    private const float Ends = 27f;

    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var clear = EditorLook.IconButton(IconName.Close, 12f, Ends, Height, "Clear", theme.Colors, () => State.Search("")).Id("settings-clear");
        return new TextField("Search settings", Query, State.Search) { ClearsOnEscape = true }
            .Id("settings-search")
            .SmallControls(theme, Height, inset: Ends)
            .Overlay(new HStack(VerticalAlignment.Center, 0f)
            {
                new Icon(IconName.Search).FontSize(13f).Foreground(Tone.Muted).Frame(Ends, Height),
                new Spacer(),
                Query.Length > 0 ? clear : null,
            });
    }
}

/// <summary>The tab for one page of the settings window, which looks like a row of the hierarchy.</summary>
internal sealed record SettingsWindowTab(SettingsWindowState State, SettingsPage Page, bool Picked, bool Dimmed) : UiView
{
    private const float Height = 28f;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        return new Pressable(
            look => new Text(Page.Title)
                .FontSize(13f)
                .Foreground(EditorLook.RowInk(Picked, colors))
                .LineLimit(1)
                .Opacity(Dimmed ? 0.4f : 1f)
                .Padding(16f, 0f)
                .AsRow(Height, Picked, look.Hovered, colors),
            () => State.Pick(Page.Id))
        .Semantics(UiRole.Tab, Page.Title, isChecked: Picked);
    }
}
