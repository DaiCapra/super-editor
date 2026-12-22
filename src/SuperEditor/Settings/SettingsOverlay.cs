using Super.Ui;

namespace SuperEditor.Settings;

/// <summary>
/// The settings window over whatever it's laid on, with the rest dimmed. It fills the frame it's given. While it's
/// closed there's nothing in it for the mouse to touch, so what's under it works as if it weren't there. While it's
/// open it takes the mouse and the wheel everywhere, and a click beside the window closes it.
/// </summary>
public sealed record SettingsOverlay(SettingsStore Store, SettingsWindowState State, IReadOnlyList<SettingsPage> Pages) : UiView
{
    /// <summary>How near the window comes to the overlay's edges when there's too little room for all of it.</summary>
    private const float Margin = 16f;

    protected override UiView Build()
    {
        bool open = Use(() => State.Open);
        return new ZStack
        {
            open ? new Rectangle().Fill(Environment.Theme.Colors.Scrim).OnClick(State.Close).Id("settings-scrim") : null,
            open ? new SettingsWindow(Store, State, Pages).Padding(Margin) : null,
        }
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity);
    }
}
