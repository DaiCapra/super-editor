using Super;
using Super.Testing;
using Super.Ui;
using static SuperEditor.Tests.RunHelp;

namespace SuperEditor.Tests.Settings;

/// <summary>How the settings window's tests find a setting's control and click it, in the window's own host and in the editor.</summary>
internal static class SettingsMouse
{
    /// <summary>Clicks the control of the setting with this label.</summary>
    public static void ClickControl<TGame>(HeadlessRun<TGame> run, string label, MouseButton button = MouseButton.Left)
        where TGame : class, IGame =>
        ClickAt(run, Middle(Control(run, label).Frame), button);

    /// <summary>The control for the setting with this label. There has to be exactly one.</summary>
    public static UiElement Control<TGame>(HeadlessRun<TGame> run, string label)
        where TGame : class, IGame =>
        run.Elements.Single(element => IsControl(element) && element.Label == label);

    public static bool IsControl(UiElement element) => element.Role is UiRole.Switch or UiRole.Slider or UiRole.Picker;
}
