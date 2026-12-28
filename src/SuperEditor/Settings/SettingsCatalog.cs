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
                ["zoom", "size", "dpi", "font", "ui"],
                settings => settings.InterfaceScale,
                (settings, value) => settings.InterfaceScale = value,
                [0.75f, 1f, 1.25f, 1.5f, 1.75f, 2f]),
            new ToggleSetting(
                "interface.vsync",
                "Wait for the display",
                "Shows each frame in step with the display, which is steadier and follows the mouse a little later.",
                ["vsync", "latency", "lag", "sluggish", "responsive", "tearing", "frame rate", "fps"],
                settings => settings.Vsync,
                (settings, value) => settings.Vsync = value),
        ]),
        new SettingsSection("Scrolling",
        [
            new NumberSetting(
                "interface.scroll-speed",
                "Scroll speed",
                "How far a list moves for each notch of the mouse wheel.",
                ["sensitivity", "distance", "lines"],
                settings => settings.ScrollSpeed,
                (settings, value) => settings.ScrollSpeed = value,
                Min: 0.25f, Max: 3f, Step: 0.25f, Unit: "×"),
        ]),
        new SettingsSection("Game",
        [
            new ToggleSetting(
                "interface.play-inside",
                "Play in the Game tab",
                "Opens the game inside the editor from the next Play on, and not in a window of its own.",
                ["game view", "embed", "window", "run", "popup", "separate"],
                settings => settings.PlayInside,
                (settings, value) => settings.PlayInside = value),
            new ToggleSetting(
                "interface.build-ahead",
                "Build ahead of Play",
                "Builds the game a moment after something in it changed, so Play starts it at once.",
                ["background", "compile", "automatic", "faster", "cook", "wait"],
                settings => settings.BuildAhead,
                (settings, value) => settings.BuildAhead = value),
        ]),
        new SettingsSection("Scenes",
        [
            new ToggleSetting(
                "interface.open-scene-files",
                "Open scenes from Explorer",
                "Double-clicked scene files open in this editor.",
                ["file type", "association", "double click", "windows", "default program"],
                settings => settings.OpenSceneFiles,
                (settings, value) => settings.OpenSceneFiles = value),
        ]),
        new SettingsSection("Records",
        [
            new ToggleSetting(
                "interface.refresh-schemas",
                "Follow the game's code",
                "Builds the game when its code has changed, so forms show its new fields.",
                ["schema", "refresh", "build", "fields", "automatic"],
                settings => settings.RefreshSchemas,
                (settings, value) => settings.RefreshSchemas = value),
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
                ["fov", "lens", "perspective", "degrees"],
                settings => settings.FieldOfView,
                (settings, value) => settings.FieldOfView = value,
                Min: 20f, Max: 100f, Step: 5f, Unit: "°"),
        ]),
        new SettingsSection("Mouse",
        [
            new NumberSetting(
                "camera.turn-speed",
                "Turn speed",
                "How far the camera turns as the mouse moves.",
                ["sensitivity", "rotate", "orbit", "look"],
                settings => settings.TurnSpeed,
                (settings, value) => settings.TurnSpeed = value,
                Min: 0.25f, Max: 3f, Step: 0.25f, Unit: "×"),
            new ToggleSetting(
                "camera.invert-look",
                "Invert vertical look",
                "Looks up when the mouse moves down while looking round.",
                ["flip", "reverse", "y axis", "pitch"],
                settings => settings.InvertLook,
                (settings, value) => settings.InvertLook = value),
            new NumberSetting(
                "camera.zoom-speed",
                "Zoom speed",
                "How far the camera moves in or out for each notch of the wheel.",
                ["scroll", "sensitivity", "dolly", "closer"],
                settings => settings.ZoomSpeed,
                (settings, value) => settings.ZoomSpeed = value,
                Min: 0.25f, Max: 3f, Step: 0.25f, Unit: "×"),
        ]),
        new SettingsSection("Flying",
        [
            new NumberSetting(
                "camera.fly-speed",
                "Fly speed",
                "How fast the camera flies, which the wheel also changes while the right button is held.",
                ["wasd", "move", "keyboard"],
                settings => settings.FlySpeed,
                (settings, value) => settings.FlySpeed = value,
                Min: 0.25f, Max: 4f, Step: 0.25f, Unit: "×"),
            new NumberSetting(
                "camera.fast-flight",
                "Faster with Shift",
                "How many times faster the camera flies while Shift is held.",
                ["sprint", "boost", "speed", "wasd"],
                settings => settings.FastFlight,
                (settings, value) => settings.FastFlight = value,
                Min: 1.5f, Max: 10f, Step: 0.5f, Unit: "×"),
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
                ["floor", "axes", "units"],
                settings => settings.ShowGrid,
                (settings, value) => settings.ShowGrid = value),
        ]),
        new SettingsSection("Snapping",
        [
            new ToggleSetting(
                "scene-view.snap-while-moving",
                "Snap while moving",
                "Moves, turns and scales an entity in steps when its handle is dragged, and freely while Ctrl is held.",
                ["grid", "snapping", "drag", "handle", "ctrl", "magnet"],
                settings => settings.SnapWhileMoving,
                (settings, value) => settings.SnapWhileMoving = value),
            new NumberSetting(
                "scene-view.snap-step",
                "Snap step",
                "How far apart the places are that Snap to grid and a drag that snaps put an entity at.",
                ["grid", "snapping", "increment", "ctrl", "units"],
                settings => settings.SnapStep,
                (settings, value) => settings.SnapStep = value,
                Min: 0.25f, Max: 4f, Step: 0.25f, Unit: ""),
            new NumberSetting(
                "scene-view.snap-angle",
                "Snap angle",
                "How many degrees at a time a drag that snaps turns an entity by.",
                ["rotate", "rotation", "turn", "snapping", "increment", "ctrl"],
                settings => settings.SnapAngle,
                (settings, value) => settings.SnapAngle = value,
                Min: 5f, Max: 90f, Step: 5f, Unit: "°"),
            new NumberSetting(
                "scene-view.snap-scale",
                "Snap scale",
                "How much at a time a drag that snaps changes an entity's scale by.",
                ["size", "resize", "snapping", "increment", "ctrl"],
                settings => settings.SnapScale,
                (settings, value) => settings.SnapScale = value,
                Min: 0.05f, Max: 1f, Step: 0.05f, Unit: ""),
        ]),
        new SettingsSection("Picture",
        [
            new ChoiceSetting(
                "scene-view.render-scale",
                "Resolution",
                "Draws the scene with fewer pixels and stretches it, which is faster and softer.",
                ["render scale", "pixels", "quality", "profile", "lag", "slow", "fps", "graphics", "performance"],
                settings => settings.RenderScale,
                (settings, value) => settings.RenderScale = value,
                [0.5f, 0.75f, 1f]),
            new ToggleSetting(
                "scene-view.sun-shadows",
                "Sun shadows",
                "Lets things block the sun and shade what's behind them.",
                ["light", "graphics", "performance"],
                settings => settings.SunShadows,
                (settings, value) => settings.SunShadows = value),
            new ToggleSetting(
                "scene-view.contact-shadows",
                "Contact shadows",
                "Adds the small shadows right where things touch.",
                ["light", "graphics", "performance"],
                settings => settings.ContactShadows,
                (settings, value) => settings.ContactShadows = value),
            new ToggleSetting(
                "scene-view.ambient-occlusion",
                "Ambient occlusion",
                "Darkens corners and creases, where less light gets in.",
                ["ao", "ssao", "shading", "graphics", "performance"],
                settings => settings.AmbientOcclusion,
                (settings, value) => settings.AmbientOcclusion = value),
            new ToggleSetting(
                "scene-view.anti-aliasing",
                "Anti-aliasing",
                "Softens the jagged steps along edges.",
                ["aa", "taa", "antialiasing", "smooth", "graphics", "performance"],
                settings => settings.AntiAliasing,
                (settings, value) => settings.AntiAliasing = value),
        ]),
    ]);
}
