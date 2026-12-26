using System.Numerics;
using Super;
using Super.Ui;

namespace SuperEditor.Play;

/// <summary>
/// Play, Stop, Pause, Step and Record, in the middle of the title bar. Play and Stop are the two halves of one switch,
/// and the filled half says where the game is: Play while it builds or plays, Stop while it doesn't. Pause is filled
/// while the running game stands still, and Step plays one tick of it. Record is red while the running game saves a
/// video of itself. A control that can do nothing now is dim, and says why when pointed at.
/// </summary>
public sealed record PlayControls(GamePlay Play) : UiView
{
    public const float SegmentWidth = 34f;
    public const float ControlHeight = 24f;
    public const float RecordWidth = 30f;

    /// <summary>How wide Pause is, and Step.</summary>
    public const float PauseWidth = 30f;

    /// <summary>The line round the switch and the room inside it, on each side.</summary>
    private const float Inset = 2f;
    private const float Gap = 6f;
    private const float Glyph = 10f;

    /// <summary>How wide a tooltip gets before its text wraps, as what stops the game from playing can take a sentence.</summary>
    private const float TipWidth = 320f;

    /// <summary>
    /// How wide the whole group is. Windows is told where it is from this, before the interface sees the mouse, so
    /// that pressing it doesn't move the window.
    /// </summary>
    public const float Width = 2f * SegmentWidth + 2f * Inset + 3f * Gap + 2f * PauseWidth + RecordWidth;

    public const string PlayId = "play";
    public const string StopId = "stop";
    public const string PauseId = "pause";
    public const string StepId = "step";
    public const string RecordId = "record";

    private static readonly Color Green = Color.Hex("#2F8F5B");
    private static readonly Color GreenInk = Color.Hex("#5FD08F");
    private static readonly Color Red = Color.Hex("#E5484D");

    protected override UiView Build()
    {
        Use(() => Play.Revision);
        Use(() => Play.Live.Revision);
        var colors = Environment.Theme.Colors;
        bool going = Play.State is PlayState.Building or PlayState.Playing;
        string name = Play.Profile?.Name ?? "the game";

        var play = Control(PlayId, "Play", going, Play.CanPlay, Play.Play,
            Play.Unavailable ?? (Play.State == PlayState.Playing
                ? $"Stop {name}, build what changed and play it again"
                : $"Play {name}: build what changed and start it"),
            going ? Green : default, going ? Color.White : GreenInk, DrawPlay);
        var stop = Control(StopId, "Stop", !going, Play.CanStop, Play.Stop,
            Play.Unavailable ?? (Play.State == PlayState.Building ? "Stop the build" : $"Stop {name}"),
            going ? default : colors.Hover, colors.Foreground, DrawStop);

        var live = Play.Live;
        string? closed = Play.Unavailable ?? live.Unavailable(name, Play.State == PlayState.Playing);
        var pause = Control(PauseId, "Pause", live.Paused, closed is null, live.Paused ? live.Resume : live.Pause,
            closed ?? (live.Paused ? $"Have {name} go on" : $"Pause {name}"),
            live.Paused ? colors.Hover : default, live.Paused ? colors.Foreground : colors.MutedForeground, DrawPause, PauseWidth);
        var step = Control(StepId, "Step", false, closed is null, live.Step,
            closed ?? "Play one tick and stay paused",
            default, colors.MutedForeground, DrawStep, PauseWidth);

        string? cant = Play.CantRecord;
        bool recording = Play.Recording;
        var record = Control(RecordId, "Record", recording, cant is null, Play.ToggleRecording,
            cant ?? (recording ? "Stop recording and save the video" : $"Record {name} to a video"),
            default, recording ? Red : colors.MutedForeground, recording ? DrawRecording : DrawRecord, RecordWidth);

        return new HStack(VerticalAlignment.Center, Gap)
        {
            new HStack(VerticalAlignment.Center, 0f) { play, stop }
                .Padding(1f)
                .Border(1f, colors.Border)
                .CornerRadius(5f),
            pause,
            step,
            record,
        }
        .Frame(width: Width, height: ControlHeight)
        .Id("play-controls");
    }

    private UiView Control(string id, string label, bool on, bool enabled, Action click, string tip, Color fill, Color ink, Action<CanvasDrawing, Color> glyph, float width = SegmentWidth)
    {
        var colors = Environment.Theme.Colors;
        return EditorLook.Clickable(look =>
        {
            var back = fill;
            if (look.Hovered && enabled)
            {
                back = fill.A > 0f ? fill.Mix(colors.Foreground, 0.14f) : colors.Hover;
            }

            var drawn = enabled ? ink : ink with { A = ink.A * 0.35f };
            return new Canvas(draw => glyph(draw, drawn))
                .Frame(Glyph, Glyph)
                .Frame(width, ControlHeight - 2f * Inset)
                .Background(back)
                .CornerRadius(3f);
        }, click)
        .Semantics(UiRole.Button, label, isChecked: on)
        .Disabled(!enabled)
        .Tooltip(EditorLook.Tip(tip, colors, TipWidth))
        .Id(id);
    }

    /// <summary>A filled triangle pointing right. The canvas has no polygon, so it's laid in thin strips with a line round them.</summary>
    private static void DrawPlay(CanvasDrawing draw, Color ink)
    {
        const float left = 1.5f;
        const float tip = 9.5f;
        const float middle = Glyph / 2f;
        const float half = 4.5f;
        const float strip = 0.5f;
        for (float y = middle - half; y < middle + half; y += strip)
        {
            float reach = (tip - left) * (1f - MathF.Abs(y + strip / 2f - middle) / half);
            draw.Rectangle(new UiRect(left, y, reach, strip), ink);
        }

        ReadOnlySpan<Vector2> outline = [new(left, middle - half), new(tip, middle), new(left, middle + half), new(left, middle - half)];
        draw.Polyline(outline, ink, 1f);
    }

    private static void DrawStop(CanvasDrawing draw, Color ink) => draw.Rectangle(new UiRect(1.5f, 1.5f, 7f, 7f), ink);

    private static void DrawPause(CanvasDrawing draw, Color ink)
    {
        draw.Rectangle(new UiRect(1.5f, 1f, 2.5f, 8f), ink);
        draw.Rectangle(new UiRect(6f, 1f, 2.5f, 8f), ink);
    }

    /// <summary>A bar with an arrowhead after it.</summary>
    private static void DrawStep(CanvasDrawing draw, Color ink)
    {
        draw.Rectangle(new UiRect(1f, 1f, 2f, 8f), ink);
        for (float y = 1f; y < 9f; y += 0.5f)
        {
            draw.Rectangle(new UiRect(4.5f, y, 5f * (1f - MathF.Abs(y + 0.25f - 5f) / 4f), 0.5f), ink);
        }
    }

    /// <summary>A ring with a dot in it.</summary>
    private static void DrawRecord(CanvasDrawing draw, Color ink)
    {
        var middle = new Vector2(Glyph / 2f);
        EditorLook.DrawRing(draw, middle, 4.4f, ink, 1.2f);
        draw.Circle(middle, 2.1f, ink);
    }

    private static void DrawRecording(CanvasDrawing draw, Color ink) => draw.Circle(new Vector2(Glyph / 2f), 5f, ink);
}
