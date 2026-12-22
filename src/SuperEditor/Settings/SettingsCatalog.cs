using System.Globalization;

namespace SuperEditor.Settings;

/// <summary>
/// Every setting the editor has and where it is in the settings window. The window, its search and the tidying of a
/// file edited by hand all read this, so a new setting is a value in <see cref="EditorSettings"/> and an entry here.
/// </summary>
public static class SettingsCatalog
{
    /// <summary>The window's pages, in the order of their tabs. It's the same list every time.</summary>
    public static IReadOnlyList<SettingsPage> Pages { get; } = [Interface(), Camera(), SceneView()];

    /// <summary>Every setting on every page, in the pages' order.</summary>
    public static IEnumerable<Setting> All => Pages.SelectMany(page => page.Items);

    private static SettingsPage Interface() => new("interface", "Interface",
    [
        new SettingsSection("Display",
        [
            new ChoiceSetting(
                "interface.scale",
                "Interface scale",
                "Makes the editor's text, buttons and panels bigger or smaller.",
                settings => settings.InterfaceScale,
                (settings, value) => settings.InterfaceScale = value,
                [
                    new SettingChoice("75%", 0.75f),
                    new SettingChoice("100%", 1f),
                    new SettingChoice("125%", 1.25f),
                    new SettingChoice("150%", 1.5f),
                    new SettingChoice("175%", 1.75f),
                    new SettingChoice("200%", 2f),
                ])
            {
                Keywords = ["zoom", "size", "dpi", "font", "ui"],
            },
        ]),
        new SettingsSection("Scrolling",
        [
            new NumberSetting(
                "interface.scroll-speed",
                "Scroll speed",
                "How far a list moves for each notch of the mouse wheel.",
                settings => settings.ScrollSpeed,
                (settings, value) => settings.ScrollSpeed = value,
                Min: 0.25f, Max: 3f, Step: 0.25f)
            {
                Format = Times,
                Keywords = ["sensitivity", "distance", "lines"],
            },
        ]),
    ]);

    private static SettingsPage Camera() => new("camera", "Camera",
    [
        new SettingsSection("View",
        [
            new NumberSetting(
                "camera.field-of-view",
                "Field of view",
                "How wide an angle the scene view shows, from top to bottom.",
                settings => settings.FieldOfView,
                (settings, value) => settings.FieldOfView = value,
                Min: 20f, Max: 100f, Step: 5f)
            {
                Format = Degrees,
                Keywords = ["fov", "lens", "perspective", "degrees"],
            },
        ]),
        new SettingsSection("Mouse",
        [
            new NumberSetting(
                "camera.turn-speed",
                "Turn speed",
                "How far the camera turns as the mouse moves.",
                settings => settings.TurnSpeed,
                (settings, value) => settings.TurnSpeed = value,
                Min: 0.25f, Max: 3f, Step: 0.25f)
            {
                Format = Times,
                Keywords = ["sensitivity", "rotate", "orbit", "look"],
            },
            new ToggleSetting(
                "camera.invert-look",
                "Invert vertical look",
                "Looks up when the mouse moves down while looking round.",
                settings => settings.InvertLook,
                (settings, value) => settings.InvertLook = value)
            {
                Keywords = ["flip", "reverse", "y axis", "pitch"],
            },
            new NumberSetting(
                "camera.zoom-speed",
                "Zoom speed",
                "How far the camera moves in or out for each notch of the wheel.",
                settings => settings.ZoomSpeed,
                (settings, value) => settings.ZoomSpeed = value,
                Min: 0.25f, Max: 3f, Step: 0.25f)
            {
                Format = Times,
                Keywords = ["scroll", "sensitivity", "dolly", "closer"],
            },
        ]),
        new SettingsSection("Flying",
        [
            new NumberSetting(
                "camera.fly-speed",
                "Fly speed",
                "How fast the camera flies through the scene.",
                settings => settings.FlySpeed,
                (settings, value) => settings.FlySpeed = value,
                Min: 0.25f, Max: 4f, Step: 0.25f)
            {
                Format = Times,
                Keywords = ["wasd", "move", "keyboard"],
            },
            new NumberSetting(
                "camera.fast-flight",
                "Faster with Shift",
                "How many times faster the camera flies while Shift is held.",
                settings => settings.FastFlight,
                (settings, value) => settings.FastFlight = value,
                Min: 1.5f, Max: 10f, Step: 0.5f)
            {
                Format = Times,
                Keywords = ["sprint", "boost", "speed", "wasd"],
            },
        ]),
    ]);

    private static SettingsPage SceneView() => new("scene-view", "Scene view",
    [
        new SettingsSection("Guides",
        [
            new ToggleSetting(
                "scene-view.grid",
                "Grid",
                "Draws lines on the ground to judge size and distance by.",
                settings => settings.ShowGrid,
                (settings, value) => settings.ShowGrid = value)
            {
                Keywords = ["floor", "axes", "units"],
            },
        ]),
        new SettingsSection("Picture",
        [
            new ToggleSetting(
                "scene-view.sun-shadows",
                "Sun shadows",
                "Lets things block the sun and shade what's behind them.",
                settings => settings.SunShadows,
                (settings, value) => settings.SunShadows = value)
            {
                Keywords = ["light", "graphics", "performance"],
            },
            new ToggleSetting(
                "scene-view.contact-shadows",
                "Contact shadows",
                "Adds the small shadows right where things touch.",
                settings => settings.ContactShadows,
                (settings, value) => settings.ContactShadows = value)
            {
                Keywords = ["light", "graphics", "performance"],
            },
            new ToggleSetting(
                "scene-view.ambient-occlusion",
                "Ambient occlusion",
                "Darkens corners and creases, where less light gets in.",
                settings => settings.AmbientOcclusion,
                (settings, value) => settings.AmbientOcclusion = value)
            {
                Keywords = ["ao", "ssao", "shading", "graphics", "performance"],
            },
            new ToggleSetting(
                "scene-view.anti-aliasing",
                "Anti-aliasing",
                "Softens the jagged steps along edges.",
                settings => settings.AntiAliasing,
                (settings, value) => settings.AntiAliasing = value)
            {
                Keywords = ["aa", "taa", "antialiasing", "smooth", "graphics", "performance"],
            },
        ]),
    ]);

    private static string Times(float value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "×";

    private static string Degrees(float value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "°";
}
