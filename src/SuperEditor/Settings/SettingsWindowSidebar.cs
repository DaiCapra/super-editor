using Super.Ui;

namespace SuperEditor.Settings;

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
