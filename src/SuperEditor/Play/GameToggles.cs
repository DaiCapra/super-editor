using Super.Ui;
using SuperEditor.Keyboard;
using SuperEditor.Logging;
using SuperEditor.Settings;

namespace SuperEditor.Play;

/// <summary>
/// The buttons over the Game panel that say how much room a game gets while it plays: the window, or the whole screen.
/// Each is lit while it's on.
/// </summary>
internal sealed record GameToggles(SettingsStore Settings) : UiView
{
    public const string MaximizeId = "maximize-game";
    public const string BorderlessId = "borderless-game";

    protected override UiView Build()
    {
        bool maximized = Use(() => Settings.Values.MaximizeGame);
        bool borderless = Use(() => Settings.Values.BorderlessGame);
        string? keys = Use(() => Shortcuts.Borderless.In(Settings.Values))?.ToString();
        string back = keys is null ? "" : $" ({keys} goes back)";
        return new HStack(VerticalAlignment.Center, 4f)
        {
            Toggle(MaximizeId, "Maximize on play", maximized,
                maximized ? "Keep the panels round the game while you play" : "Fill the window with the game while you play",
                settings => settings.MaximizeGame = !settings.MaximizeGame),
            Toggle(BorderlessId, "Borderless on play", borderless,
                borderless ? "Keep the game in the editor's window while you play" : $"Cover the screen with the game while you play{back}",
                settings => settings.BorderlessGame = !settings.BorderlessGame),
        };
    }

    private UiView Toggle(string id, string name, bool on, string tip, Action<EditorSettings> change) =>
        new LogButton(id, name, tip, () => Settings.Change(change), new Text(name).FontSize(12f).Padding(8f, 0f)) { On = on };
}
