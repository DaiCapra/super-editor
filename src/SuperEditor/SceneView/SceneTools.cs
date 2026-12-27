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
            new SceneToolButton("frame", "Frame selection", "Look at what's selected, or at the whole scene (F)", EditorIcon.Focus,
                tools => tools.Sources.Now.FrameSelection()),
            new SceneToolMenu("view", "Which side the scene is seen from. Turning the camera goes back to perspective",
                tools => tools.Session.Camera.View == CameraView.Perspective ? "3D" : tools.Session.Camera.View.ToString(),
                tools =>
                [
                    .. CameraViews.All.Select(view => new MenuItem(view.ToString(), () => tools.Session.Camera.LookFrom(view))
                    {
                        Checked = view == tools.Session.Camera.View,
                        Shortcut = KeyOf(view),
                    }),
                    MenuItem.Divider,
                    new MenuItem("Align camera with view", tools.Edits.AimCamera)
                    {
                        Shortcut = "Ctrl+Shift+F",
                        Disabled = !CanAim(tools),
                    },
                ]) { Follows = CanAim },
        ],
        [
            Handle(HandleTool.Move, "Move", "Move what's selected along an arrow (W)", EditorIcon.Move),
            Handle(HandleTool.Rotate, "Rotate", "Turn what's selected round the one picked last with a ring (E)", EditorIcon.Rotate),
            Handle(HandleTool.Scale, "Scale", "Make what's selected bigger or smaller with a box, the middle one for all axes (R)", EditorIcon.Scale),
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
                Snap)
            {
                IsDisabled = tools => !CanPut(tools, tools.Session.Selection),
            },
            Toggle("snap-moves", "Snap while moving",
                "Move, turn and scale things in steps when you drag their handle. Ctrl while dragging does the other", EditorIcon.Magnet,
                settings => settings.SnapWhileMoving, (settings, on) => settings.SnapWhileMoving = on),
            new SceneToolMenu("snap-step", "How far things go at a time when they snap: moving, turning and scaling",
                tools => Written(tools.Drawing.Tool, SnapGrid.StepOf(tools.Settings.Values, tools.Drawing.Tool)),
                SnapSteps),
            new SceneToolButton("floor", "Drop to the floor", "Put what's selected on what's below it, or on the ground (End)", EditorIcon.ToFloor,
                tools => tools.Sources.Now.DropToFloor())
            {
                IsDisabled = tools => !CanPut(tools, tools.Session.SelectedTops),
            },
        ],
        [
            new SceneToolMenu("picture-profile", "How finely the scene is drawn: a cheaper profile for a view that lags",
                tools => PictureProfile.Of(tools.Settings.Values)?.Name ?? PictureProfile.Custom,
                tools => [.. PictureProfile.All.Select(profile =>
                    Choice(tools, profile.Name, profile.Matches(tools.Settings.Values), profile.Apply))]),
        ],
    ];

    /// <summary>The key that <see cref="SceneControls"/> has for a view.</summary>
    private static string KeyOf(CameraView view) => view switch
    {
        CameraView.Perspective => "Num 5",
        CameraView.Top => "Num 7",
        CameraView.Bottom => "Ctrl+Num 7",
        CameraView.Front => "Num 1",
        CameraView.Back => "Ctrl+Num 1",
        CameraView.Right => "Num 3",
        _ => "Ctrl+Num 3",
    };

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
    private static SceneToolButton Handle(HandleTool tool, string label, string tip, EditorIcon icon) =>
        new("handle-" + SceneDrawing.NameOf(tool), label, tip, icon, tools => tools.Drawing.Tool = tool)
        {
            IsOn = tools => tools.Drawing.Tool == tool,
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
