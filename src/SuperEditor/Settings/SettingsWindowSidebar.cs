using Super;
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

        // A text field takes three quarters of the padding controls have here, so this is what makes it leave that room.
        var roomy = theme with { Small = theme.Small with { Height = Height, Padding = Ends / 0.75f } };
        return new TextField("Search settings", Query, State.Search) { ClearsOnEscape = true }
            .Id("settings-search")
            .Theme(roomy)
            .Overlay(new HStack(VerticalAlignment.Center, 0f)
            {
                new Icon(IconName.Search).FontSize(13f).Foreground(Tone.Muted).Frame(Ends, Height),
                new Spacer(),
                Query.Length > 0 ? ClearButton() : null,
            });
    }

    private UiView ClearButton()
    {
        var colors = Environment.Theme.Colors;
        return new Pressable(
            look => new Icon(IconName.Close)
                .FontSize(12f)
                .Foreground(look.Hovered ? colors.Foreground : colors.MutedForeground)
                .Frame(Ends, Height),
            () => State.Search(""))
        {
            Focusable = false,
        }
        .Semantics(UiRole.Button, "Clear")
        .Id("settings-clear");
    }
}

/// <summary>The tab for one page of the settings window, which looks like a row of the hierarchy.</summary>
internal sealed record SettingsWindowTab(SettingsWindowState State, SettingsPage Page, bool Picked, bool Dimmed) : UiView
{
    private const float Height = 28f;

    private static readonly Color PickedFill = Color.Hex("#2B4C7E");
    private static readonly Color PickedHover = Color.Hex("#335A94");

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        return new Pressable(look =>
        {
            var fill = Picked ? (look.Hovered ? PickedHover : PickedFill) : look.Hovered ? colors.Hover : default;
            var ink = Picked ? colors.Foreground : colors.Foreground.Mix(colors.MutedForeground, 0.25f);
            return new Text(Page.Title)
                .FontSize(13f)
                .Foreground(ink)
                .LineLimit(1)
                .Opacity(Dimmed ? 0.4f : 1f)
                .Padding(16f, 0f)
                .Frame(height: Height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
                .Background(fill);
        }, () => State.Pick(Page.Id))
        .Semantics(UiRole.Tab, Page.Title, isChecked: Picked);
    }
}
