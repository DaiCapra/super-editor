using Super;
using Super.Ui;
using SuperEditor.Icons;

namespace SuperEditor.Play;

/// <summary>
/// "Run this scene", Play, Stop, Pause, Step and Record, in the middle of the title bar. The first starts the game in the
/// scene that's open, and is filled while the game that plays was started in one. Play and Stop are the two halves of
/// one switch, and the filled half says where the game is: Play while it builds or plays, Stop while it doesn't. Pause
/// is filled while the running game stands still, and Step plays one tick of it. Record is red while the running game
/// saves a video of itself. A control that can do nothing now is dim, and says why when pointed at.
/// </summary>
public sealed record PlayControls(GamePlay Play, SceneSession Session) : UiView
{
    public const float SegmentWidth = 34f;
    public const float ControlHeight = 24f;
    public const float RecordWidth = 30f;

    /// <summary>How wide "Run this scene" is.</summary>
    public const float SceneWidth = 30f;

    /// <summary>How wide Pause is, and Step.</summary>
    public const float PauseWidth = 30f;

    /// <summary>The line round the switch and the room inside it, on each side.</summary>
    private const float Inset = 2f;
    private const float Gap = 6f;
    private const float IconSize = 12f;

    /// <summary>How wide a tooltip gets before its text wraps, as what stops the game from playing can take a sentence.</summary>
    private const float TipWidth = 320f;

    /// <summary>
    /// How wide the whole group is. Windows is told where it is from this, before the interface sees the mouse, so
    /// that pressing it doesn't move the window.
    /// </summary>
    public const float Width = SceneWidth + 2f * SegmentWidth + 2f * Inset + 4f * Gap + 2f * PauseWidth + RecordWidth;

    public const string SceneId = "play-scene";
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

        string? open = Use(() => Session.Name);
        string? cantRun = Play.CantPlayScene(open);
        bool inScene = Play.Scene is not null;
        var scene = Control(SceneId, "Run this scene", inScene, cantRun is null && Play.CanPlay, () => Play.PlayScene(open!),
            cantRun ?? (Play.State == PlayState.Playing
                ? $"Run this scene: stop {name}, build what changed and start it in {open}"
                : $"Run this scene: build what changed and start {name} in {open}"),
            inScene ? colors.Hover : default, GreenInk, EditorIcon.Clapperboard, SceneWidth);

        var play = Control(PlayId, "Play", going, Play.CanPlay, Play.Play,
            Play.Unavailable ?? (Play.State == PlayState.Playing
                ? $"Stop {name}, build what changed and play it again"
                : $"Play {name}: build what changed and start it"),
            going ? Green : default, going ? Color.White : GreenInk, EditorIcon.Play);
        var stop = Control(StopId, "Stop", !going, Play.CanStop, Play.Stop,
            Play.Unavailable ?? (Play.State == PlayState.Building ? "Stop the build" : $"Stop {name}"),
            going ? default : colors.Hover, colors.Foreground, EditorIcon.Stop);

        var live = Play.Live;
        string? closed = Play.Unavailable ?? live.Unavailable(name, Play.State == PlayState.Playing);
        var pause = Control(PauseId, "Pause", live.Paused, closed is null, live.Paused ? live.Resume : live.Pause,
            closed ?? (live.Paused ? $"Have {name} go on" : $"Pause {name}"),
            live.Paused ? colors.Hover : default, live.Paused ? colors.Foreground : colors.MutedForeground, EditorIcon.Pause, PauseWidth);
        var step = Control(StepId, "Step", false, closed is null, live.Step,
            closed ?? "Play one tick and stay paused",
            default, colors.MutedForeground, EditorIcon.Step, PauseWidth);

        string? cant = Play.CantRecord;
        bool recording = Play.Recording;
        var record = Control(RecordId, "Record", recording, cant is null, Play.ToggleRecording,
            cant ?? (recording ? "Stop recording and save the video" : $"Record {name} to a video"),
            default, recording ? Red : colors.MutedForeground, recording ? EditorIcon.Disc : EditorIcon.Record, RecordWidth);

        return new HStack(VerticalAlignment.Center, Gap)
        {
            scene,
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

    private UiView Control(string id, string label, bool on, bool enabled, Action click, string tip, Color fill, Color ink, EditorIcon icon, float width = SegmentWidth)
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
            return EditorIcons.View(icon, IconSize, drawn)
                .Frame(width, ControlHeight - 2f * Inset)
                .Background(back)
                .CornerRadius(3f);
        }, click)
        .Semantics(UiRole.Button, label, isChecked: on)
        .Disabled(!enabled)
        .Tooltip(EditorLook.Tip(tip, colors, TipWidth))
        .Id(id);
    }
}
