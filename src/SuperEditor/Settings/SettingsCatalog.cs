using SuperEditor.Keyboard;

namespace SuperEditor.Settings;

/// <summary>
/// Every setting the editor has and where it is in the settings window. The window, its search and the tidying of a
/// file edited by hand all read this, so a new setting is a value in <see cref="EditorSettings"/> and an entry here.
/// </summary>
public static class SettingsCatalog
{
    /// <summary>The window's pages, in the order of their tabs. It's the same list every time.</summary>
    public static IReadOnlyList<SettingsPage> Pages { get; } = [Interface(), Camera(), SceneView(), ShortcutKeys()];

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
                "Steadier frames, but the mouse lags slightly.",
                ["vsync", "latency", "lag", "sluggish", "responsive", "tearing", "frame rate", "fps"],
                settings => settings.Vsync,
                (settings, value) => settings.Vsync = value),
        ]),
        new SettingsSection("Scrolling",
        [
            new NumberSetting(
                "interface.scroll-speed",
                "Scroll speed",
                "How far lists move per wheel notch.",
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
                "Plays the game in the editor, not in its own window.",
                ["game view", "embed", "window", "run", "popup", "separate"],
                settings => settings.PlayInside,
                (settings, value) => settings.PlayInside = value),
            new ToggleSetting(
                "interface.maximize-game",
                "Maximize on play",
                "Gives the Game tab the whole window while you play.",
                ["game view", "fullscreen", "full screen", "big", "large", "maximise"],
                settings => settings.MaximizeGame,
                (settings, value) => settings.MaximizeGame = value),
            new ToggleSetting(
                "interface.borderless-game",
                "Borderless on play",
                "Covers the whole screen with the game while you play.",
                ["fullscreen", "full screen", "immersive", "monitor"],
                settings => settings.BorderlessGame,
                (settings, value) => settings.BorderlessGame = value),
            new ToggleSetting(
                "interface.mute-game",
                "Mute the game",
                "Plays the game without sound.",
                ["audio", "volume", "silent", "quiet", "music"],
                settings => settings.MuteGame,
                (settings, value) => settings.MuteGame = value),
            new ToggleSetting(
                "interface.build-ahead",
                "Build ahead of Play",
                "Builds after each change, so Play starts at once.",
                ["background", "compile", "automatic", "faster", "cook", "wait"],
                settings => settings.BuildAhead,
                (settings, value) => settings.BuildAhead = value),
            new ToggleSetting(
                "interface.keep-game-ready",
                "Keep the game loaded",
                "Loads it after each build, so Play is instant.",
                ["background", "instant", "faster", "standby", "preload", "memory", "wait"],
                settings => settings.KeepGameReady,
                (settings, value) => settings.KeepGameReady = value),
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
                "Builds when code changes, so forms show new fields.",
                ["schema", "refresh", "build", "fields", "automatic"],
                settings => settings.RefreshSchemas,
                (settings, value) => settings.RefreshSchemas = value),
        ]),
    ]);

    /// <summary>Every shortcut there is, so a new one needs no entry here.</summary>
    private static SettingsPage ShortcutKeys() => new("shortcuts", "Shortcuts",
        [.. Shortcuts.Groups.Select(group => new SettingsSection(group.Title, [.. group.Items.Select(shortcut => new ShortcutSetting(shortcut))]))]);

    private static SettingsPage Camera() => new("camera", "Camera",
    [
        new SettingsSection("View",
        [
            new NumberSetting(
                "camera.field-of-view",
                "Field of view",
                "The scene view's vertical angle.",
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
                "Moving the mouse down looks up.",
                ["flip", "reverse", "y axis", "pitch"],
                settings => settings.InvertLook,
                (settings, value) => settings.InvertLook = value),
            new NumberSetting(
                "camera.zoom-speed",
                "Zoom speed",
                "How far the camera moves per wheel notch.",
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
                "How fast the camera flies, also set by the wheel in flight.",
                ["wasd", "move", "keyboard"],
                settings => settings.FlySpeed,
                (settings, value) => settings.FlySpeed = value,
                Min: 0.25f, Max: 4f, Step: 0.25f, Unit: "×"),
            new NumberSetting(
                "camera.fast-flight",
                "Faster with Shift",
                "How much faster the camera flies with Shift.",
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
                "Shows a grid on the ground.",
                ["floor", "axes", "units"],
                settings => settings.ShowGrid,
                (settings, value) => settings.ShowGrid = value),
        ]),
        new SettingsSection("Snapping",
        [
            new ToggleSetting(
                "scene-view.snap-while-moving",
                "Snap while moving",
                "Drags handles in steps, or freely while Ctrl is held.",
                ["grid", "snapping", "drag", "handle", "ctrl", "magnet"],
                settings => settings.SnapWhileMoving,
                (settings, value) => settings.SnapWhileMoving = value),
            new NumberSetting(
                "scene-view.snap-step",
                "Snap step",
                "Distance between snap positions.",
                ["grid", "snapping", "increment", "ctrl", "units"],
                settings => settings.SnapStep,
                (settings, value) => settings.SnapStep = value,
                Min: 0.25f, Max: 4f, Step: 0.25f, Unit: ""),
            new NumberSetting(
                "scene-view.snap-angle",
                "Snap angle",
                "Degrees per snap.",
                ["rotate", "rotation", "turn", "snapping", "increment", "ctrl"],
                settings => settings.SnapAngle,
                (settings, value) => settings.SnapAngle = value,
                Min: 5f, Max: 90f, Step: 5f, Unit: "°"),
            new NumberSetting(
                "scene-view.snap-scale",
                "Snap scale",
                "Scale change per snap.",
                ["size", "resize", "snapping", "increment", "ctrl"],
                settings => settings.SnapScale,
                (settings, value) => settings.SnapScale = value,
                Min: 0.05f, Max: 1f, Step: 0.05f, Unit: ""),
        ]),
        new SettingsSection("Picture",
        [
            new ProfileSetting(
                "scene-view.quality",
                "Quality",
                "Sets resolution, shadows, shading and smoothing, where lower is faster.",
                ["picture", "profile", "fast", "balanced", "best", "lag", "slow", "fps", "graphics", "performance"]),
            new ChoiceSetting(
                "scene-view.render-scale",
                "Resolution",
                "Lower is faster and softer.",
                ["render scale", "pixels", "quality", "profile", "lag", "slow", "fps", "graphics", "performance"],
                settings => settings.RenderScale,
                (settings, value) => settings.RenderScale = value,
                [0.5f, 0.75f, 1f]),
            new ToggleSetting(
                "scene-view.sun-shadows",
                "Sun shadows",
                "Shadows cast by the sun.",
                ["light", "graphics", "performance"],
                settings => settings.SunShadows,
                (settings, value) => settings.SunShadows = value),
            new ToggleSetting(
                "scene-view.contact-shadows",
                "Contact shadows",
                "Small shadows where things touch.",
                ["light", "graphics", "performance"],
                settings => settings.ContactShadows,
                (settings, value) => settings.ContactShadows = value),
            new ToggleSetting(
                "scene-view.ambient-occlusion",
                "Ambient occlusion",
                "Darkens corners and creases.",
                ["ao", "ssao", "shading", "graphics", "performance"],
                settings => settings.AmbientOcclusion,
                (settings, value) => settings.AmbientOcclusion = value),
            new ToggleSetting(
                "scene-view.anti-aliasing",
                "Anti-aliasing",
                "Smooths jagged edges.",
                ["aa", "taa", "antialiasing", "smooth", "graphics", "performance"],
                settings => settings.AntiAliasing,
                (settings, value) => settings.AntiAliasing = value),
        ]),
    ]);
}
