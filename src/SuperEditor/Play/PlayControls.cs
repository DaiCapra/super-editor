using Super;
using Super.Ui;
using SuperEditor.Icons;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

namespace SuperEditor.Play;

/// <summary>
/// Play, Stop, Pause, Step, Record and the game's sound, in the middle of the title bar. Play and Stop are the two halves of
/// one switch, and the filled half says where the game is: Play while it builds or plays, Stop while it doesn't. Pause
/// is filled while the running game stands still, and Step plays one tick of it. Record is red while the running game
/// saves a video of itself. A control that can do nothing now is dim, and says why when pointed at.
/// </summary>
public sealed record PlayControls(GamePlay Play, EditorSettings Settings, Action ToggleSound) : UiView
{
    public const float SegmentWidth = 34f;
    public const float ControlHeight = 24f;
    public const float RecordWidth = 30f;
    public const float SoundWidth = 30f;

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
    public const float Width = 2f * SegmentWidth + 2f * Inset + 4f * Gap + 2f * PauseWidth + RecordWidth + SoundWidth;

    public const string PlayId = "play";
    public const string StopId = "stop";
    public const string PauseId = "pause";
    public const string StepId = "step";
    public const string RecordId = "record";
    public const string SoundId = "sound";

    private static readonly Color Green = Color.Hex("#2F8F5B");
    internal static readonly Color GreenInk = Color.Hex("#5FD08F");
    private static readonly Color Red = Color.Hex("#E5484D");

    protected override UiView Build()
    {
        Use(() => Play.Revision);
        Use(() => Play.Live.Revision);
        string? playKeys = Use(() => Shortcuts.Play.In(Settings))?.ToString();
        string? stopKeys = Use(() => Shortcuts.Stop.In(Settings))?.ToString();
        var colors = Environment.Theme.Colors;
        bool going = Play.State is PlayState.Building or PlayState.Playing;
        string name = Play.Profile?.Name ?? "the game";

        var play = Control(PlayId, "Play", going, Play.CanPlayOrStop, Play.PlayOrStop,
            Play.Unavailable ?? (Play.State == PlayState.Playing
                ? $"Stop {name}"
                : $"Play {name}"),
            going ? Green : default, going ? Color.White : GreenInk, EditorIcon.Play, keys: playKeys);
        var stop = Control(StopId, "Stop", !going, Play.CanStop, Play.Stop,
            Play.Unavailable ?? (Play.State == PlayState.Building ? "Stop the build" : $"Stop {name}"),
            going ? default : colors.Hover, colors.Foreground, EditorIcon.Stop, keys: stopKeys);

        var live = Play.Live;
        string? closed = Play.Unavailable ?? live.Unavailable(name, Play.State == PlayState.Playing);
        var pause = Control(PauseId, "Pause", live.Paused, closed is null, live.Paused ? live.Resume : live.Pause,
            closed ?? (live.Paused ? $"Resume {name}" : $"Pause {name}"),
            live.Paused ? colors.Hover : default, live.Paused ? colors.Foreground : colors.MutedForeground, EditorIcon.Pause, PauseWidth);
        var step = Control(StepId, "Step", false, closed is null, live.Step,
            closed ?? "Play one tick",
            default, colors.MutedForeground, EditorIcon.Step, PauseWidth);

        string? cant = Play.CantRecord;
        bool recording = Play.Recording;
        var record = Control(RecordId, "Record", recording, cant is null, Play.ToggleRecording,
            cant ?? (recording ? "Stop recording" : $"Record {name}"),
            default, recording ? Red : colors.MutedForeground, recording ? EditorIcon.Disc : EditorIcon.Record, RecordWidth);

        // It's for the next game too, so it works while none plays.
        bool muted = Use(() => Settings.MuteGame);
        string? silent = Play.Unavailable ?? (OperatingSystem.IsWindows() ? null : "Only works on Windows.");
        var sound = Control(SoundId, "Sound", !muted, silent is null, ToggleSound,
            silent ?? (muted ? $"Unmute {name}" : $"Mute {name}"),
            default, muted ? Red : colors.MutedForeground, muted ? EditorIcon.SoundOff : EditorIcon.Sound, SoundWidth);

        return new HStack(VerticalAlignment.Center, Gap)
        {
            new HStack(VerticalAlignment.Center, 0f) { play, stop }
                .Padding(1f)
                .Border(1f, colors.Border)
                .CornerRadius(5f),
            pause,
            step,
            record,
            sound,
        }
        .Frame(width: Width, height: ControlHeight)
        .Id("play-controls");
    }

    private UiView Control(string id, string label, bool on, bool enabled, Action click, string tip, Color fill, Color ink, EditorIcon icon, float width = SegmentWidth, string? keys = null)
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
        .Tooltip(EditorLook.Tip(tip, colors, TipWidth, keys))
        .Id(id);
    }
}
