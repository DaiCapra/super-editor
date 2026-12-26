using System.Globalization;
using Super.Ui;
using SuperEditor.Icons;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// Every tool on the scene view's toolbar, in the order they show, in the groups a line is drawn between. A new tool
/// is an entry here and nothing else: the toolbar shows whatever this lists.
/// </summary>
public static class SceneTools
{
    /// <summary>The steps the toolbar offers to snap by. The settings window has every step there is.</summary>
    private static readonly float[] Steps = [0.25f, 0.5f, 1f, 2f];

    /// <summary>The tools in their groups. It's the same list every time.</summary>
    public static IReadOnlyList<IReadOnlyList<SceneTool>> Groups { get; } =
    [
        [
            new SceneToolButton("frame", "Frame selection", "Look at what's selected, or at the whole scene (F)", EditorIcon.Focus,
                tools => tools.Session.FrameSelection()),
        ],
        [
            Mode(DrawMode.Wireframe, "Wireframe", "Draw only the edges of things", EditorIcon.Globe),
            Mode(DrawMode.ShadedWireframe, "Shaded wireframe", "Draw things lit, with the box round each over them", EditorIcon.Globe, EditorIcon.Disc),
            Mode(DrawMode.Unlit, "Unlit", "Draw things in their own colours, with no light or shadow", EditorIcon.Disc),
            Mode(DrawMode.Shaded, "Shaded", "Draw things lit by the sun and the sky", EditorIcon.HalfLit),
        ],
        [
            Toggle("grid", "Grid", "Show the grid on the ground", EditorIcon.Grid,
                settings => settings.ShowGrid, (settings, on) => settings.ShowGrid = on),
            new SceneToolButton("snap", "Snap to grid", "Put what's selected at the nearest place of the snap grid (Ctrl+G)", EditorIcon.GridCheck,
                tools => tools.Edits.Snap(tools.Session.Selection))
            {
                IsDisabled = tools => !tools.Session.Selection.Any(tools.Edits.CanSnap),
            },
            Toggle("snap-moves", "Snap while moving",
                "Move things in steps of the snap grid when you drag them. Ctrl while dragging does the other", EditorIcon.Magnet,
                settings => settings.SnapWhileMoving, (settings, on) => settings.SnapWhileMoving = on),
            new SceneToolMenu("snap-step", "How far apart the places of the snap grid are",
                tools => Written(SnapGrid.StepOf(tools.Settings.Values)),
                tools => [.. Steps.Select(step =>
                    Choice(tools, Written(step), step == tools.Settings.Values.SnapStep, settings => settings.SnapStep = step))]),
        ],
        [
            new SceneToolMenu("picture-profile", "How finely the scene is drawn: a cheaper profile for a view that lags",
                tools => PictureProfile.Of(tools.Settings.Values)?.Name ?? PictureProfile.Custom,
                tools => [.. PictureProfile.All.Select(profile =>
                    Choice(tools, profile.Name, profile.Matches(tools.Settings.Values), profile.Apply))]),
        ],
    ];

    /// <summary>A button that picks one way of drawing the scene, and is on while that's the one. Its id is the mode's own name.</summary>
    private static SceneToolButton Mode(DrawMode mode, string label, string tip, EditorIcon icon, EditorIcon? fill = null) =>
        new(SceneDrawing.NameOf(mode), label, tip, icon, tools => tools.Drawing.Mode = mode)
        {
            Fill = fill,
            IsOn = tools => tools.Drawing.Mode == mode,
        };

    /// <summary>A button that switches one of the settings on and off.</summary>
    private static SceneToolButton Toggle(
        string id, string label, string tip, EditorIcon icon, Func<EditorSettings, bool> get, Action<EditorSettings, bool> set) =>
        new(id, label, tip, icon, tools => tools.Settings.Change(settings => set(settings, !get(settings))))
        {
            IsOn = tools => get(tools.Settings.Values),
        };

    /// <summary>One thing to pick from a menu that changes the settings, with a check while it's what they have.</summary>
    private static MenuItem Choice(SceneToolContext tools, string name, bool picked, Action<EditorSettings> pick) =>
        new(name, () => tools.Settings.Change(pick)) { Checked = picked };

    private static string Written(float step) => step.ToString("0.##", CultureInfo.InvariantCulture);
}
