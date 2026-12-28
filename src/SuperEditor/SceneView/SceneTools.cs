using System.Globalization;
using Super.Ui;
using SuperEditor.Icons;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// Every tool on the scene view's toolbar, in the order they show, in the groups a line is drawn between. A new tool
/// is an entry here and nothing else: the toolbar shows whatever this lists.
/// </summary>
public static class SceneTools
{
    /// <summary>
    /// The steps the toolbar offers to snap by, for each handle: units, degrees and times its size. The settings window has
    /// every step there is.
    /// </summary>
    private static readonly (HandleTool Tool, float[] Steps)[] Steps =
        [(HandleTool.Move, [0.25f, 0.5f, 1f, 2f]), (HandleTool.Rotate, [5f, 15f, 45f, 90f]), (HandleTool.Scale, [0.1f, 0.25f, 0.5f, 1f])];

    /// <summary>The tools in their groups. It's the same list every time.</summary>
    public static IReadOnlyList<IReadOnlyList<SceneTool>> Groups { get; } =
    [
        [
            new SceneToolButton("frame", "Frame selection", "Frame the selection, or the whole scene", EditorIcon.Focus,
                tools => tools.Sources.Now.FrameSelection()) { Shortcut = Shortcuts.Frame },
            new SceneToolMenu("view", "View from",
                tools => tools.Session.Camera.View == CameraView.Perspective ? "3D" : tools.Session.Camera.View.ToString(),
                tools =>
                [
                    .. CameraViews.All.Select(view => new MenuItem(view.ToString(), () => tools.Session.Camera.LookFrom(view))
                    {
                        Checked = view == tools.Session.Camera.View,
                        Shortcut = Shortcuts.Of(view).Shown(tools.Settings.Values),
                    }),
                    MenuItem.Divider,
                    new MenuItem("Align camera with view", tools.Edits.AimCamera)
                    {
                        Shortcut = Shortcuts.AimCamera.Shown(tools.Settings.Values),
                        Disabled = !CanAim(tools),
                    },
                ]) { Follows = tools => (CanAim(tools), tools.Settings.Revision) },
        ],
        [
            Handle(HandleTool.Move, "Move", "Move", EditorIcon.Move, Shortcuts.Move),
            Handle(HandleTool.Rotate, "Rotate", "Rotate", EditorIcon.Rotate, Shortcuts.Rotate),
            Handle(HandleTool.Scale, "Scale", "Scale", EditorIcon.Scale, Shortcuts.Scale),
        ],
        [
            Mode(DrawMode.Wireframe, "Wireframe", "Wireframe", EditorIcon.Globe),
            Mode(DrawMode.ShadedWireframe, "Shaded wireframe", "Shaded wireframe", EditorIcon.Globe, EditorIcon.Disc),
            Mode(DrawMode.Unlit, "Unlit", "Unlit", EditorIcon.Disc),
            Mode(DrawMode.Shaded, "Shaded", "Shaded", EditorIcon.HalfLit),
        ],
        [
            Toggle("grid", "Grid", "Grid", EditorIcon.Grid,
                settings => settings.ShowGrid, (settings, on) => settings.ShowGrid = on),
            new SceneToolButton("snap", "Snap to grid", "Snap to grid", EditorIcon.GridCheck,
                Snap)
            {
                IsDisabled = tools => !CanPut(tools, tools.Session.Selection),
                Shortcut = Shortcuts.Snap,
            },
            Toggle("snap-moves", "Snap while moving",
                "Snap while moving (Ctrl for the opposite)", EditorIcon.Magnet,
                settings => settings.SnapWhileMoving, (settings, on) => settings.SnapWhileMoving = on),
            new SceneToolMenu("snap-step", "Snap step",
                tools => Written(tools.Drawing.Tool, SnapGrid.StepOf(tools.Settings.Values, tools.Drawing.Tool)),
                SnapSteps),
        ],
    ];

    /// <summary>Whether a camera is selected that can be given the view. A running game moves its own.</summary>
    private static bool CanAim(SceneToolContext tools) => tools.Sources.Live is null && CameraAim.CanAim(tools.Session);

    /// <summary>Whether something selected can be put elsewhere: one of these entities of the open scene, or the running game's.</summary>
    private static bool CanPut(SceneToolContext tools, IReadOnlyList<string> paths) =>
        tools.Sources.Live is { } live ? live.CanMove : paths.Any(tools.Edits.CanSnap);

    private static void Snap(SceneToolContext tools)
    {
        if (tools.Sources.Live is { } live)
        {
            live.Snap(SnapGrid.StepOf(tools.Settings.Values));
        }
        else
        {
            tools.Edits.Snap(tools.Session.Selection);
        }
    }

    /// <summary>A button that picks the handle of what's selected, and is on while that's the one.</summary>
    private static SceneToolButton Handle(HandleTool tool, string label, string tip, EditorIcon icon, Shortcut shortcut) =>
        new("handle-" + SceneDrawing.NameOf(tool), label, tip, icon, tools => tools.Drawing.Tool = tool)
        {
            IsOn = tools => tools.Drawing.Tool == tool,
            Shortcut = shortcut,
        };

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

    /// <summary>The steps to pick from, those of one handle under those of another. The toolbar shows the one of the handle that's picked.</summary>
    private static IReadOnlyList<MenuItem> SnapSteps(SceneToolContext tools)
    {
        var items = new List<MenuItem>();
        foreach (var (tool, steps) in Steps)
        {
            if (items.Count > 0)
            {
                items.Add(MenuItem.Divider);
            }

            float now = SnapGrid.StepOf(tools.Settings.Values, tool);
            items.AddRange(steps.Select(step => Choice(tools, Written(tool, step), step == now, settings => SnapGrid.SetStep(settings, tool, step))));
        }

        return items;
    }

    /// <summary>A step as it reads on the toolbar, such as <c>0.25</c>, <c>15°</c> or <c>0.1×</c>.</summary>
    private static string Written(HandleTool tool, float step) => step.ToString("0.##", CultureInfo.InvariantCulture) + tool switch
    {
        HandleTool.Rotate => "°",
        HandleTool.Scale => "×",
        _ => "",
    };
}
