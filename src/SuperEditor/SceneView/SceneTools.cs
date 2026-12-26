using System.Globalization;
using System.Numerics;
using Super;
using Super.Ui;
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

    /// <summary>How wide and tall the box is that a glyph is drawn in.</summary>
    private const float Size = SceneToolbar.GlyphSize;

    private static readonly Vector2 Middle = new(Size / 2f);

    /// <summary>How far the ball reaches from the middle in the glyphs of the ways to draw the scene.</summary>
    private const float Ball = Size / 2f - 1f;

    /// <summary>The tools in their groups. It's the same list every time.</summary>
    public static IReadOnlyList<IReadOnlyList<SceneTool>> Groups { get; } =
    [
        [
            new SceneToolButton("frame", "Frame selection", "Look at what's selected, or at the whole scene (F)", DrawFrame,
                tools => tools.Session.FrameSelection()),
        ],
        [
            Mode(DrawMode.Wireframe, "Wireframe", "Draw only the edges of things", DrawWireframe),
            Mode(DrawMode.ShadedWireframe, "Shaded wireframe", "Draw things lit, with their edges over them", DrawShadedWireframe),
            Mode(DrawMode.Unlit, "Unlit", "Draw things in their own colours, with no light or shadow", DrawUnlit),
            Mode(DrawMode.Shaded, "Shaded", "Draw things lit by the sun and the sky", DrawShaded),
        ],
        [
            Toggle("grid", "Grid", "Show the grid on the ground", DrawGrid,
                settings => settings.ShowGrid, (settings, on) => settings.ShowGrid = on),
            new SceneToolButton("snap", "Snap to grid", "Put what's selected at the nearest place of the snap grid (Ctrl+G)", DrawSnap,
                tools => tools.Edits.Snap(tools.Session.Selection))
            {
                IsDisabled = tools => !tools.Session.Selection.Any(tools.Edits.CanSnap),
            },
            Toggle("snap-moves", "Snap while moving",
                "Move things in steps of the snap grid when you drag them. Ctrl while dragging does the other", DrawMagnet,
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
    private static SceneToolButton Mode(DrawMode mode, string label, string tip, Action<CanvasDrawing, Color> glyph) =>
        new(SceneDrawing.NameOf(mode), label, tip, glyph, tools => tools.Drawing.Mode = mode)
        {
            IsOn = tools => tools.Drawing.Mode == mode,
        };

    /// <summary>A button that switches one of the settings on and off.</summary>
    private static SceneToolButton Toggle(
        string id, string label, string tip, Action<CanvasDrawing, Color> glyph, Func<EditorSettings, bool> get, Action<EditorSettings, bool> set) =>
        new(id, label, tip, glyph, tools => tools.Settings.Change(settings => set(settings, !get(settings))))
        {
            IsOn = tools => get(tools.Settings.Values),
        };

    /// <summary>One thing to pick from a menu that changes the settings, with a check while it's what they have.</summary>
    private static MenuItem Choice(SceneToolContext tools, string name, bool picked, Action<EditorSettings> pick) =>
        new(name, () => tools.Settings.Change(pick)) { Checked = picked };

    private static string Written(float step) => step.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The four corners of a frame round a dot.</summary>
    private static void DrawFrame(CanvasDrawing draw, Color ink)
    {
        const float reach = Size / 2f - 1.5f;
        const float arm = 3.5f;
        foreach (var way in new Vector2[] { new(-1f, -1f), new(1f, -1f), new(1f, 1f), new(-1f, 1f) })
        {
            var corner = Middle + reach * way;
            ReadOnlySpan<Vector2> arms = [corner - new Vector2(arm * way.X, 0f), corner, corner - new Vector2(0f, arm * way.Y)];
            draw.Polyline(arms, ink, 1.3f);
        }

        draw.Circle(Middle, 1.8f, ink);
    }

    /// <summary>A ball as its outline and the lines round it.</summary>
    private static void DrawWireframe(CanvasDrawing draw, Color ink)
    {
        EditorLook.DrawRing(draw, Middle, Ball, ink, 1.2f);
        draw.Line(Middle - new Vector2(Ball, 0f), Middle + new Vector2(Ball, 0f), ink, 1.1f);
        draw.Line(Middle - new Vector2(0f, Ball), Middle + new Vector2(0f, Ball), ink, 1.1f);
    }

    /// <summary>The same ball, filled in faintly.</summary>
    private static void DrawShadedWireframe(CanvasDrawing draw, Color ink)
    {
        draw.Circle(Middle, Ball, ink with { A = ink.A * 0.45f });
        DrawWireframe(draw, ink);
    }

    /// <summary>A ball in one flat colour.</summary>
    private static void DrawUnlit(CanvasDrawing draw, Color ink) => draw.Circle(Middle, Ball + 0.5f, ink);

    /// <summary>A ball that's light on one side and dark on the other.</summary>
    private static void DrawShaded(CanvasDrawing draw, Color ink)
    {
        draw.Circle(Middle, Ball + 0.5f, ink with { A = ink.A * 0.4f });
        draw.Circle(Middle + new Vector2(-1.6f, -1.6f), Ball - 2.2f, ink);
        EditorLook.DrawRing(draw, Middle, Ball, ink, 1.2f);
    }

    /// <summary>Three lines each way.</summary>
    private static void DrawGrid(CanvasDrawing draw, Color ink)
    {
        for (float at = 2.5f; at < Size; at += 4.5f)
        {
            DrawCross(draw, at, ink);
        }
    }

    /// <summary>Two lines that cross, and a dot where they do.</summary>
    private static void DrawSnap(CanvasDrawing draw, Color ink)
    {
        DrawCross(draw, Size / 2f, ink);
        draw.Circle(Middle, 3.2f, ink);
    }

    /// <summary>One line down and one across, each this far from the edge it runs along.</summary>
    private static void DrawCross(CanvasDrawing draw, float at, Color ink)
    {
        const float end = Size - 0.5f;
        draw.Line(new Vector2(at, 0.5f), new Vector2(at, end), ink, 1.2f);
        draw.Line(new Vector2(0.5f, at), new Vector2(end, at), ink, 1.2f);
    }

    /// <summary>A horseshoe magnet with its two poles up.</summary>
    private static void DrawMagnet(CanvasDrawing draw, Color ink)
    {
        const float left = 3f;
        const float right = Size - left;
        const float bend = Size - 6f;
        ReadOnlySpan<Vector2> shoe =
        [
            new(left, 6f), new(left, bend), new(left + 1.2f, bend + 2.8f), new(Size / 2f, bend + 4f),
            new(right - 1.2f, bend + 2.8f), new(right, bend), new(right, 6f),
        ];
        draw.Polyline(shoe, ink, 2.6f);

        // The poles, apart from the shoe.
        draw.Line(new Vector2(left, 0.5f), new Vector2(left, 1.5f), ink, 2.6f);
        draw.Line(new Vector2(right, 0.5f), new Vector2(right, 1.5f), ink, 2.6f);
    }
}
