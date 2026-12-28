using Super;
using Super.Testing;
using Super.Ui;

namespace SuperEditor.Tests.Settings;

/// <summary>How the settings window's tests find a setting's control and click it, in the window's own host and in the editor.</summary>
internal static class SettingsMouse
{
    extension<TGame>(HeadlessRun<TGame> run)
        where TGame : class, IGame
    {
        /// <summary>Clicks the control of the setting with this label.</summary>
        public void ClickControl(string label, MouseButton button = MouseButton.Left) => run.ClickAt(run.Control(label).Frame.Middle, button);

        /// <summary>The control for the setting with this label. There has to be exactly one.</summary>
        public UiElement Control(string label) => run.Elements.Single(element => element.IsControl && element.Label == label);
    }

    extension(UiElement element)
    {
        public bool IsControl => element.Role is UiRole.Switch or UiRole.Slider or UiRole.Picker || element.Id is string id && id.StartsWith("keys:", StringComparison.Ordinal);
    }
}
